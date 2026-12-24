using LatsubnetBackend.Application.Common.Interfaces;
using LatsubnetBackend.Application.Features.Products;
using LatsubnetBackend.Domain.Entities;
using LatsubnetBackend.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LatsubnetBackend.Application.Features.Partner;

/// <summary>
/// Helper lintas-handler untuk order partner Open API:
/// - mendeteksi order partner (PaymentMethod "PARTNER", tidak ditagih),
/// - mengembalikan stok tanpa refund dana,
/// - mengirim webhook callback ke partner saat status final.
/// </summary>
internal static class PartnerOrderHelper
{
    public const string PaymentMethodPartner = "PARTNER";

    public static bool IsPartnerOrder(Order order) =>
        string.Equals(order.PaymentMethod, PaymentMethodPartner, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Kembalikan stok untuk order partner yang gagal. Tidak ada refund dana karena
    /// partner tidak pernah ditagih (payment method PARTNER / no charge).
    /// </summary>
    public static async Task RestoreStockAsync(
        AppDbContext db,
        IRedisCacheService cache,
        Order order,
        string reason,
        CancellationToken cancellationToken)
    {
        await db.Products
            .Where(p => p.Id == order.ProductId && !p.UnlimitedStock)
            .ExecuteUpdateAsync(s => s
                .SetProperty(p => p.Stock, p => p.Stock + 1)
                .SetProperty(p => p.UpdatedAt, DateTime.UtcNow), cancellationToken);

        await cache.RemoveAsync(GetProductsQueryHandler.ProductCatalogCacheKey, cancellationToken);

        db.TransactionLogs.Add(new TransactionLog
        {
            OrderId = order.Id,
            EventType = "PartnerOrderFailed",
            Source = "ApiPartner",
            Status = "Failed",
            Message = reason
        });
    }

    /// <summary>
    /// Kirim callback ke webhook partner bila order ini order partner dengan status final.
    /// Aman dipanggil untuk semua order: hanya kirim bila PaymentMethod "PARTNER",
    /// status Success/Failed, dan partner punya CallbackUrl.
    /// </summary>
    public static async Task DispatchFinalWebhookAsync(
        AppDbContext db,
        IPartnerWebhookService webhook,
        Order order,
        CancellationToken cancellationToken)
    {
        if (!IsPartnerOrder(order))
        {
            return;
        }

        if (order.DigiflazzStatus is not ("Success" or "Failed"))
        {
            return;
        }

        if (order.UserId is null)
        {
            return;
        }

        var partner = await db.Users.AsNoTracking()
            .Where(u => u.Id == order.UserId.Value)
            .Select(u => new { u.CallbackUrl, u.CallbackSecret })
            .FirstOrDefaultAsync(cancellationToken);

        if (partner is null || string.IsNullOrWhiteSpace(partner.CallbackUrl))
        {
            return;
        }

        var payload = new PartnerWebhookPayload(
            order.DigiflazzStatus == "Success" ? "order.success" : "order.failed",
            order.PartnerRefId,
            order.OrderCode,
            order.BuyerSkuCode,
            order.CustomerNo,
            order.DigiflazzStatus,
            order.DigiflazzSn,
            order.DigiflazzMessage ?? string.Empty,
            order.Amount,
            DateTime.UtcNow);

        await webhook.DispatchOrderStatusAsync(payload, partner.CallbackUrl, partner.CallbackSecret, cancellationToken);
    }
}
