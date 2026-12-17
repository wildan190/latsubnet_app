using LatsubnetBackend.Application.Common.Interfaces;
using LatsubnetBackend.Application.Features.Products;
using LatsubnetBackend.Domain.Entities;
using LatsubnetBackend.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LatsubnetBackend.Application.Features.Orders;

internal static class OrderCompensationHelper
{
    /// <summary>
    /// Melindungi dana customer jika transaksi Digiflazz gagal setelah pembayaran lunas:
    /// mengembalikan stok lokal (jika terbatas) dan mencoba auto-refund via Midtrans
    /// (atau menandai RefundPending jika kanal pembayaran memerlukan refund manual oleh admin).
    /// </summary>
    public static async Task CompensateFailedFulfillmentAsync(
        AppDbContext db,
        IMidtransService midtransService,
        IRedisCacheService cache,
        Order order,
        string reason,
        bool restoreStock,
        CancellationToken cancellationToken)
    {
        // Atomic claim di DB: hanya satu proses yang boleh melakukan restore stok + refund
        var claimedForRefund = await db.Orders
            .Where(o => o.Id == order.Id && o.PaymentStatus == "Paid")
            .ExecuteUpdateAsync(s => s
                .SetProperty(o => o.PaymentStatus, "Refunding")
                .SetProperty(o => o.UpdatedAt, DateTime.UtcNow), cancellationToken);

        if (claimedForRefund == 0)
        {
            return;
        }

        if (restoreStock)
        {
            var product = await db.Products.FirstOrDefaultAsync(p => p.Id == order.ProductId, cancellationToken);
            if (product is not null && !product.UnlimitedStock)
            {
                product.Stock += 1;
                product.UpdatedAt = DateTime.UtcNow;
                await cache.RemoveAsync(GetProductsQueryHandler.ActiveProductsCacheKey, cancellationToken);
            }
        }

        var refund = await midtransService.RefundTransactionAsync(
            order.OrderCode,
            order.Amount,
            reason,
            cancellationToken);

        order.PaymentStatus = refund.Success ? "Refunded" : "RefundPending";
        order.UpdatedAt = DateTime.UtcNow;

        db.TransactionLogs.Add(new TransactionLog
        {
            OrderId = order.Id,
            EventType = "MidtransRefund",
            Source = "Midtrans",
            Status = order.PaymentStatus,
            Message = refund.Success
                ? $"Dana Rp {order.Amount:N0} otomatis dikembalikan ({refund.RefundKey}): {refund.Message}"
                : $"Auto-refund tidak didukung kanal {order.PaymentMethod}, menunggu refund manual admin: {refund.Message}",
            PayloadJson = refund.RawJson
        });
    }
}
