using LatsubnetBackend.Application.Common.Interfaces;
using LatsubnetBackend.Application.DTOs;
using LatsubnetBackend.Application.Features.Partner;
using LatsubnetBackend.Domain.Entities;
using LatsubnetBackend.Infrastructure.Persistence;
using MapsterMapper;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LatsubnetBackend.Application.Features.Orders;

public record CheckOrderStatusCommand(string OrderCode) : IRequest<OrderDto>;

public class CheckOrderStatusCommandHandler(
    AppDbContext db,
    IDigiflazzService digiflazzService,
    IMidtransService midtransService,
    IRedisCacheService cache,
    IPartnerWebhookService webhook,
    IMapper mapper) : IRequestHandler<CheckOrderStatusCommand, OrderDto>
{
    public async Task<OrderDto> Handle(CheckOrderStatusCommand request, CancellationToken cancellationToken)
    {
        var order = await db.Orders
            .Include(o => o.Product)
            .Include(o => o.TransactionLogs)
            .FirstOrDefaultAsync(o => o.OrderCode == request.OrderCode, cancellationToken)
            ?? throw new KeyNotFoundException($"Order {request.OrderCode} tidak ditemukan.");

        if (order.PaymentStatus != "Paid")
        {
            throw new InvalidOperationException("Pembayaran order ini belum lunas.");
        }

        // Sesuai dokumentasi Digiflazz: cegah pemanggilan cek status berulang < 1 menit (anti race-condition)
        if (order.UpdatedAt > DateTime.UtcNow.AddSeconds(-60) &&
            order.TransactionLogs.Any(l => l.EventType == "DigiflazzCheckStatus" && l.CreatedAt > DateTime.UtcNow.AddSeconds(-60)))
        {
            throw new InvalidOperationException("Mohon tunggu minimal 1 menit sebelum melakukan cek status ulang.");
        }

        var isPostpaid = string.Equals(order.Product?.Type, "Pascabayar", StringComparison.OrdinalIgnoreCase);
        var refId = order.DigiflazzRefId ?? order.OrderCode;

        var res = await digiflazzService.CheckTransactionStatusAsync(
            order.BuyerSkuCode,
            order.CustomerNo,
            refId,
            isPostpaid,
            cancellationToken);

        var wasAlreadyFailed = order.DigiflazzStatus == "Failed";
        order.DigiflazzStatus = res.Status.ToLowerInvariant() switch
        {
            "sukses" or "success" => "Success",
            "gagal" or "failed" => "Failed",
            _ => "Pending"
        };
        if (!string.IsNullOrWhiteSpace(res.Sn))
        {
            order.DigiflazzSn = res.Sn;
        }
        order.DigiflazzMessage = res.Message;
        if (order.DigiflazzStatus == "Success" && order.CompletedAt is null)
        {
            order.CompletedAt = DateTime.UtcNow;
        }
        order.UpdatedAt = DateTime.UtcNow;

        db.TransactionLogs.Add(new TransactionLog
        {
            OrderId = order.Id,
            EventType = "DigiflazzCheckStatus",
            Source = "Digiflazz",
            Status = order.DigiflazzStatus,
            Message = $"Cek status ke Digiflazz: {res.Status} - {res.Message}",
            PayloadJson = res.RawJson
        });

        if (order.DigiflazzStatus == "Failed" && !wasAlreadyFailed)
        {
            if (PartnerOrderHelper.IsPartnerOrder(order))
            {
                // Order partner: kembalikan stok saja, tanpa refund (partner tidak ditagih).
                await PartnerOrderHelper.RestoreStockAsync(
                    db, cache, order, $"Transaksi Digiflazz gagal: {res.Message}", cancellationToken);
            }
            else
            {
                await OrderCompensationHelper.CompensateFailedFulfillmentAsync(
                    db, midtransService, cache, order,
                    $"Transaksi Digiflazz gagal: {res.Message}", restoreStock: true, cancellationToken);
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        await PartnerOrderHelper.DispatchFinalWebhookAsync(db, webhook, order, cancellationToken);
        return mapper.Map<OrderDto>(order);
    }
}
