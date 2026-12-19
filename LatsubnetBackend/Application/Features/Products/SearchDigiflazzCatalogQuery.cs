using LatsubnetBackend.Application.Common.Interfaces;
using LatsubnetBackend.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LatsubnetBackend.Application.Features.Products;

public record DigiflazzCatalogSearchItem(
    string BuyerSkuCode,
    string ProductName,
    string Category,
    string Brand,
    string Type,
    decimal Price,
    bool IsAvailable,
    bool UnlimitedStock,
    int Stock,
    string? Description,
    bool AlreadyInStore);

public record SearchDigiflazzCatalogQuery(string? Search = null, string Cmd = "prepaid")
    : IRequest<List<DigiflazzCatalogSearchItem>>;

/// <summary>
/// Katalog Digiflazz + waktu pengambilan, disimpan di cache agar panggilan ke
/// Digiflazz hemat. Bila Digiflazz menolak (mis. limit pricelist rc:83), data lama
/// tetap disajikan (serve-stale) daripada gagal.
/// </summary>
public sealed record CachedDigiflazzCatalog(DateTime FetchedAtUtc, List<DigiflazzPriceItem> Items);

public class SearchDigiflazzCatalogQueryHandler(
    IDigiflazzService digiflazzService,
    IRedisCacheService cache,
    AppDbContext db,
    ILogger<SearchDigiflazzCatalogQueryHandler> logger) : IRequestHandler<SearchDigiflazzCatalogQuery, List<DigiflazzCatalogSearchItem>>
{
    // Tidak ada panggilan ke Digiflazz selama data masih "segar".
    private static readonly TimeSpan FreshWindow = TimeSpan.FromMinutes(30);
    // Data lama disimpan lebih lama sebagai fallback bila Digiflazz menolak.
    private static readonly TimeSpan RetainWindow = TimeSpan.FromHours(24);

    public async Task<List<DigiflazzCatalogSearchItem>> Handle(
        SearchDigiflazzCatalogQuery request,
        CancellationToken cancellationToken)
    {
        var cmd = string.Equals(request.Cmd, "pasca", StringComparison.OrdinalIgnoreCase) ? "pasca" : "prepaid";
        var cacheKey = $"ppob:digiflazz:catalog:{cmd}";

        var cached = await cache.GetAsync<CachedDigiflazzCatalog>(cacheKey, cancellationToken);
        var isFresh = cached is not null && DateTime.UtcNow - cached.FetchedAtUtc < FreshWindow;

        List<DigiflazzPriceItem> items = [];
        if (isFresh)
        {
            items = cached!.Items;
        }
        else
        {
            try
            {
                items = await digiflazzService.GetPriceListAsync(cmd, cancellationToken);
                await cache.SetAsync(cacheKey, new CachedDigiflazzCatalog(DateTime.UtcNow, items), RetainWindow, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException && cached is not null)
            {
                logger.LogWarning(ex, "Gagal refresh katalog Digiflazz ({Cmd}); memakai data cache lama.", cmd);
                items = cached.Items;
            }
        }

        var existingSkus = (await db.Products.AsNoTracking()
            .Select(p => p.BuyerSkuCode)
            .ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var q = request.Search?.Trim();
        var filtered = string.IsNullOrWhiteSpace(q)
            ? items
            : items.Where(i =>
                i.BuyerSkuCode.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                i.ProductName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                i.Brand.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                i.Category.Contains(q, StringComparison.OrdinalIgnoreCase));

        return filtered
            .OrderBy(i => existingSkus.Contains(i.BuyerSkuCode.Trim()))
            .ThenBy(i => i.ProductName)
            .Take(100)
            .Select(i => new DigiflazzCatalogSearchItem(
                i.BuyerSkuCode.Trim(),
                i.ProductName,
                string.IsNullOrWhiteSpace(i.Brand) ? i.Category : i.Brand,
                i.Brand,
                i.Type,
                i.Price,
                i.BuyerProductStatus && i.SellerProductStatus,
                i.UnlimitedStock,
                i.Stock,
                i.Description,
                existingSkus.Contains(i.BuyerSkuCode.Trim())))
            .ToList();
    }
}
