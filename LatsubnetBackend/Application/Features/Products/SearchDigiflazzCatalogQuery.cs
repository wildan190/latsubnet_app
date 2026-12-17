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

public class SearchDigiflazzCatalogQueryHandler(
    IDigiflazzService digiflazzService,
    IRedisCacheService cache,
    AppDbContext db) : IRequestHandler<SearchDigiflazzCatalogQuery, List<DigiflazzCatalogSearchItem>>
{
    public async Task<List<DigiflazzCatalogSearchItem>> Handle(
        SearchDigiflazzCatalogQuery request,
        CancellationToken cancellationToken)
    {
        var cmd = string.Equals(request.Cmd, "pasca", StringComparison.OrdinalIgnoreCase) ? "pasca" : "prepaid";
        var cacheKey = $"ppob:digiflazz:catalog:{cmd}";

        var items = await cache.GetAsync<List<DigiflazzPriceItem>>(cacheKey, cancellationToken);
        if (items is null)
        {
            items = await digiflazzService.GetPriceListAsync(cmd, cancellationToken);
            await cache.SetAsync(cacheKey, items, TimeSpan.FromMinutes(3), cancellationToken);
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
