using LatsubnetBackend.Application.Common.Interfaces;
using LatsubnetBackend.Application.DTOs;
using LatsubnetBackend.Application.Features.Partner;
using LatsubnetBackend.Domain.Entities;
using LatsubnetBackend.Infrastructure.Persistence;
using MapsterMapper;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LatsubnetBackend.Application.Features.Orders;

public record ProcessDigiflazzWebhookCommand(
    string RefId,
    string Status,
    string? Sn,
    string Message,
    string? SignatureHeader,
    string RawPayload) : IRequest<OrderDto>;

public class ProcessDigiflazzWebhookCommandHandler(
    AppDbContext db,
    IDigiflazzService digiflazzService,
    IMidtransService midtransService,
    IRedisCacheService cache,
    IPartnerWebhookService webhook,
    IMapper mapper) : IRequestHandler<ProcessDigiflazzWebhookCommand, OrderDto>
{
    public async Task<OrderDto> Handle(ProcessDigiflazzWebhookCommand request, CancellationToken cancellationToken)
    {
        if (!digiflazzService.VerifyWebhookSignature(request.RawPayload, request.SignatureHeader))
        {
            throw new UnauthorizedAccessException("Signature webhook Digiflazz tidak valid.");
        }

        var order = await db.Orders
            .Include(o => o.TransactionLogs)
            .FirstOrDefaultAsync(o => o.DigiflazzRefId == request.RefId || o.OrderCode == request.RefId, cancellationToken)
            ?? throw new KeyNotFoundException($"Order dengan RefId {request.RefId} tidak ditemukan.");

        var mappedStatus = request.Status.Trim().ToLowerInvariant() switch
        {
            "sukses" or "success" => "Success",
            "gagal" or "failed" => "Failed",
            _ => "Processing"
        };

        var wasAlreadyFailed = order.DigiflazzStatus == "Failed";
        order.DigiflazzStatus = mappedStatus;
        if (!string.IsNullOrWhiteSpace(request.Sn))
        {
            order.DigiflazzSn = request.Sn;
        }
        order.DigiflazzMessage = request.Message;
        if (mappedStatus == "Success")
        {
            order.CompletedAt = DateTime.UtcNow;
        }
        order.UpdatedAt = DateTime.UtcNow;

        db.TransactionLogs.Add(new TransactionLog
        {
            OrderId = order.Id,
            EventType = "DigiflazzWebhook",
            Source = "Digiflazz",
            Status = mappedStatus,
            Message = $"Webhook Digiflazz: {request.Status} - {request.Message}",
            PayloadJson = request.RawPayload
        });

        if (mappedStatus == "Failed" && !wasAlreadyFailed)
        {
            if (PartnerOrderHelper.IsPartnerOrder(order))
            {
                // Order partner: kembalikan stok saja, tanpa refund (partner tidak ditagih).
                await PartnerOrderHelper.RestoreStockAsync(
                    db, cache, order, $"Webhook Digiflazz gagal: {request.Message}", cancellationToken);
            }
            else
            {
                await OrderCompensationHelper.CompensateFailedFulfillmentAsync(
                    db, midtransService, cache, order,
                    $"Webhook Digiflazz gagal: {request.Message}", restoreStock: true, cancellationToken);
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        await PartnerOrderHelper.DispatchFinalWebhookAsync(db, webhook, order, cancellationToken);
        return mapper.Map<OrderDto>(order);
    }
}
