using System.Text.Json;
using LatsubnetBackend.Application.Common.Interfaces;
using LatsubnetBackend.Application.DTOs;
using LatsubnetBackend.Application.Features.Products;
using LatsubnetBackend.Domain.Entities;
using LatsubnetBackend.Infrastructure.Persistence;
using MapsterMapper;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LatsubnetBackend.Application.Features.Orders;

public record ProcessMidtransNotificationCommand(
    string OrderId,
    string TransactionStatus,
    string StatusCode,
    string GrossAmount,
    string SignatureKey,
    string? FraudStatus,
    string RawPayload) : IRequest<OrderDto>;

public class ProcessMidtransNotificationCommandHandler(
    AppDbContext db,
    IMidtransService midtransService,
    IDigiflazzService digiflazzService,
    IRedisCacheService cache,
    IMapper mapper) : IRequestHandler<ProcessMidtransNotificationCommand, OrderDto>
{
    public async Task<OrderDto> Handle(ProcessMidtransNotificationCommand request, CancellationToken cancellationToken)
    {
        if (!midtransService.VerifyNotificationSignature(
                request.OrderId,
                request.StatusCode,
                request.GrossAmount,
                request.SignatureKey))
        {
            throw new UnauthorizedAccessException("Signature Midtrans tidak valid.");
        }

        var order = await db.Orders
            .Include(o => o.TransactionLogs)
            .FirstOrDefaultAsync(o => o.OrderCode == request.OrderId, cancellationToken)
            ?? throw new KeyNotFoundException($"Order {request.OrderId} tidak ditemukan.");

        db.TransactionLogs.Add(new TransactionLog
        {
            OrderId = order.Id,
            EventType = "MidtransWebhook",
            Source = "Midtrans",
            Status = request.TransactionStatus,
            Message = $"Notifikasi Midtrans diterima: {request.TransactionStatus}",
            PayloadJson = request.RawPayload
        });

        var txStatus = request.TransactionStatus.ToLowerInvariant();
        var isSettled = txStatus == "settlement" ||
                        (txStatus == "capture" && request.FraudStatus?.ToLowerInvariant() == "accept");

        if (isSettled)
        {
            // Atomic claim di DB untuk mencegah race condition jika Midtrans mengirim webhook ganda bersamaan
            var claimed = await db.Orders
                .Where(o => o.Id == order.Id && o.PaymentStatus == "Pending")
                .ExecuteUpdateAsync(s => s
                    .SetProperty(o => o.PaymentStatus, "Paid")
                    .SetProperty(o => o.PaidAt, DateTime.UtcNow)
                    .SetProperty(o => o.DigiflazzRefId, order.OrderCode)
                    .SetProperty(o => o.UpdatedAt, DateTime.UtcNow), cancellationToken);

            if (claimed == 0)
            {
                await db.Entry(order).ReloadAsync(cancellationToken);
                await db.SaveChangesAsync(cancellationToken);
                return mapper.Map<OrderDto>(order);
            }

            order.PaymentStatus = "Paid";
            order.PaidAt = DateTime.UtcNow;
            order.DigiflazzRefId = order.OrderCode;
            order.UpdatedAt = DateTime.UtcNow;

            // Step 3: Check Digiflazz balance before ordering
            var balanceResult = await digiflazzService.CheckBalanceAsync(cancellationToken);
            db.TransactionLogs.Add(new TransactionLog
            {
                OrderId = order.Id,
                EventType = "DigiflazzBalanceCheck",
                Source = "Digiflazz",
                Status = balanceResult.Success ? "OK" : "Error",
                Message = balanceResult.Success
                    ? $"Saldo Digiflazz: Rp {balanceResult.Balance:N0} (Dibutuhkan: Rp {order.BasePrice:N0})"
                    : balanceResult.Message,
                PayloadJson = balanceResult.RawJson
            });

            if (!balanceResult.Success || balanceResult.Balance < order.BasePrice)
            {
                order.DigiflazzStatus = "Failed";
                order.DigiflazzMessage = balanceResult.Success
                    ? "Saldo akun Digiflazz tidak mencukupi untuk memproses pesanan."
                    : $"Gagal cek saldo Digiflazz: {balanceResult.Message}";
                order.UpdatedAt = DateTime.UtcNow;

                await OrderCompensationHelper.CompensateFailedFulfillmentAsync(
                    db, midtransService, cache, order,
                    order.DigiflazzMessage, restoreStock: false, cancellationToken);

                await db.SaveChangesAsync(cancellationToken);
                return mapper.Map<OrderDto>(order);
            }

            // Forward order to Digiflazz (Prepaid topup atau Postpaid pay-pasca)
            var refId = order.OrderCode;
            order.DigiflazzRefId = refId;
            order.DigiflazzStatus = "Processing";

            var product = await db.Products.FirstOrDefaultAsync(p => p.Id == order.ProductId, cancellationToken);
            var isPostpaid = string.Equals(product?.Type, "Pascabayar", StringComparison.OrdinalIgnoreCase);

            var digiResult = isPostpaid
                ? await digiflazzService.PayPostpaidAsync(order.BuyerSkuCode, order.CustomerNo, refId, cancellationToken)
                : await digiflazzService.CreateTransactionAsync(order.BuyerSkuCode, order.CustomerNo, refId, maxPrice: order.Amount, cancellationToken: cancellationToken);

            if (digiResult.Price.HasValue && digiResult.Price.Value > 0)
            {
                order.BasePrice = digiResult.Price.Value;
            }

            order.DigiflazzStatus = MapDigiflazzStatus(digiResult.Status);
            order.DigiflazzSn = digiResult.Sn;
            order.DigiflazzMessage = digiResult.Message;
            if (order.DigiflazzStatus == "Success")
            {
                order.CompletedAt = DateTime.UtcNow;
            }
            order.UpdatedAt = DateTime.UtcNow;

            // Kurangi stok lokal sementara jika produk Digiflazz berstok terbatas dan transaksi diterima
            if (digiResult.Success && product is not null && !product.UnlimitedStock && product.Stock > 0)
            {
                product.Stock -= 1;
                product.UpdatedAt = DateTime.UtcNow;
                await cache.RemoveAsync(GetProductsQueryHandler.ProductCatalogCacheKey, cancellationToken);
            }

            db.TransactionLogs.Add(new TransactionLog
            {
                OrderId = order.Id,
                EventType = "DigiflazzOrderSent",
                Source = "Digiflazz",
                Status = order.DigiflazzStatus,
                Message = digiResult.Message,
                PayloadJson = digiResult.RawJson
            });

            if (order.DigiflazzStatus == "Failed")
            {
                await OrderCompensationHelper.CompensateFailedFulfillmentAsync(
                    db, midtransService, cache, order,
                    $"Top-up Digiflazz gagal: {digiResult.Message}", restoreStock: false, cancellationToken);
            }
        }
        else if (txStatus is "refund" or "partial_refund")
        {
            order.PaymentStatus = "Refunded";
            order.UpdatedAt = DateTime.UtcNow;
        }
        else if (txStatus is "expire" or "cancel" or "deny" or "failure")
        {
            order.PaymentStatus = txStatus == "expire" ? "Expired" : "Failed";
            order.DigiflazzStatus = "Cancelled";
            order.UpdatedAt = DateTime.UtcNow;
        }

        await db.SaveChangesAsync(cancellationToken);
        return mapper.Map<OrderDto>(order);
    }

    private static string MapDigiflazzStatus(string raw) => raw.Trim().ToLowerInvariant() switch
    {
        "sukses" or "success" => "Success",
        "gagal" or "failed" => "Failed",
        _ => "Processing"
    };
}
