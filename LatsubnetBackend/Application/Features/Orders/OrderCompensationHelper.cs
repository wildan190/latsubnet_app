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
    /// - Member (UserId ada): refund ke Saldo Akun di dalam DB Transaction atomik.
    /// - Guest (UserId null / bayar via Midtrans): panggil API Refund Midtrans (atau tandai RefundPending untuk refund manual admin).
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
        await using var dbTx = await db.Database.BeginTransactionAsync(cancellationToken);

        // Atomic claim di DB: hanya satu proses yang boleh melakukan restore stok + refund
        var claimedForRefund = await db.Orders
            .Where(o => o.Id == order.Id && o.PaymentStatus == "Paid")
            .ExecuteUpdateAsync(s => s
                .SetProperty(o => o.PaymentStatus, "Refunding")
                .SetProperty(o => o.UpdatedAt, DateTime.UtcNow), cancellationToken);

        if (claimedForRefund == 0)
        {
            await dbTx.RollbackAsync(cancellationToken);
            return;
        }

        if (restoreStock)
        {
            await db.Products
                .Where(p => p.Id == order.ProductId && !p.UnlimitedStock)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(p => p.Stock, p => p.Stock + 1)
                    .SetProperty(p => p.UpdatedAt, DateTime.UtcNow), cancellationToken);

            await cache.RemoveAsync(GetProductsQueryHandler.ProductCatalogCacheKey, cancellationToken);
        }

        if (order.UserId.HasValue)
        {
            await db.Users
                .Where(u => u.Id == order.UserId.Value)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(u => u.Balance, u => u.Balance + order.Amount)
                    .SetProperty(u => u.UpdatedAt, DateTime.UtcNow), cancellationToken);

            var newBalance = await db.Users
                .Where(u => u.Id == order.UserId.Value)
                .Select(u => u.Balance)
                .FirstAsync(cancellationToken);

            await db.Orders
                .Where(o => o.Id == order.Id)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(o => o.PaymentStatus, "Refunded")
                    .SetProperty(o => o.UpdatedAt, DateTime.UtcNow), cancellationToken);

            db.WalletTransactions.Add(new WalletTransaction
            {
                UserId = order.UserId.Value,
                Type = "Refund",
                Amount = order.Amount,
                BalanceAfter = newBalance,
                ReferenceCode = order.OrderCode,
                Status = "Success",
                PaymentMethod = "WALLET",
                Description = $"Refund otomatis order {order.OrderCode}: {reason}"
            });

            db.TransactionLogs.Add(new TransactionLog
            {
                OrderId = order.Id,
                EventType = "WalletRefund",
                Source = "Wallet",
                Status = "Refunded",
                Message = $"Dana Rp {order.Amount:N0} otomatis dikembalikan ke Saldo Akun: {reason}"
            });

            await db.SaveChangesAsync(cancellationToken);
            await dbTx.CommitAsync(cancellationToken);

            order.PaymentStatus = "Refunded";
            order.UpdatedAt = DateTime.UtcNow;
            return;
        }

        await db.SaveChangesAsync(cancellationToken);
        await dbTx.CommitAsync(cancellationToken);

        // Guest order (Midtrans): lakukan refund via API Midtrans di luar DB lock
        var refund = await midtransService.RefundTransactionAsync(order.OrderCode, order.Amount, reason, cancellationToken);
        var finalStatus = refund.Success ? "Refunded" : "RefundPending";

        await db.Orders
            .Where(o => o.Id == order.Id)
            .ExecuteUpdateAsync(s => s
                .SetProperty(o => o.PaymentStatus, finalStatus)
                .SetProperty(o => o.UpdatedAt, DateTime.UtcNow), cancellationToken);

        db.TransactionLogs.Add(new TransactionLog
        {
            OrderId = order.Id,
            EventType = "MidtransRefund",
            Source = "Midtrans",
            Status = finalStatus,
            Message = refund.Success
                ? $"Dana Guest Rp {order.Amount:N0} otomatis di-refund via Midtrans ({refund.RefundKey}): {refund.Message}"
                : $"Auto-refund Midtrans tidak didukung kanal {order.PaymentMethod}, menunggu refund manual admin: {refund.Message}",
            PayloadJson = refund.RawJson
        });
        await db.SaveChangesAsync(cancellationToken);

        order.PaymentStatus = finalStatus;
        order.UpdatedAt = DateTime.UtcNow;
    }
}
