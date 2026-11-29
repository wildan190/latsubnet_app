using LatsubnetBackend.Application.Common.Interfaces;
using LatsubnetBackend.Domain.Entities;
using LatsubnetBackend.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LatsubnetBackend.Application.Features.Products;

public record SyncDigiflazzProductsCommand(decimal MarkupAmount = 1500m) : IRequest<SyncProductsResult>;

public record SyncProductsResult(int Inserted, int Updated, int TotalFetched);

public class SyncDigiflazzProductsCommandHandler(
    AppDbContext db,
    IDigiflazzService digiflazzService,
    IRedisCacheService cache) : IRequestHandler<SyncDigiflazzProductsCommand, SyncProductsResult>
{
    public async Task<SyncProductsResult> Handle(SyncDigiflazzProductsCommand request, CancellationToken cancellationToken)
    {
        var items = await digiflazzService.GetPriceListAsync(cancellationToken);
        var existingBySku = await db.Products.ToDictionaryAsync(p => p.BuyerSkuCode, cancellationToken);

        int inserted = 0;
        int updated = 0;

        foreach (var item in items)
        {
            var sku = item.BuyerSkuCode.Trim().ToUpperInvariant();
            if (string.IsNullOrEmpty(sku)) continue;

            if (existingBySku.TryGetValue(sku, out var existing))
            {
                existing.BasePrice = item.Price;
                if (existing.SellingPrice < item.Price)
                {
                    existing.SellingPrice = item.Price + request.MarkupAmount;
                }
                existing.IsActive = item.BuyerProductStatus && item.SellerProductStatus;
                existing.UnlimitedStock = item.UnlimitedStock;
                existing.Stock = item.Stock;
                existing.UpdatedAt = DateTime.UtcNow;
                updated++;
            }
            else
            {
                var product = new Product
                {
                    BuyerSkuCode = sku,
                    Name = item.ProductName,
                    Category = string.IsNullOrWhiteSpace(item.Brand) ? item.Category : ToTitleCase(item.Brand),
                    Brand = item.Brand,
                    Type = item.Type,
                    Description = item.Description,
                    BasePrice = item.Price,
                    SellingPrice = item.Price + request.MarkupAmount,
                    IsActive = item.BuyerProductStatus && item.SellerProductStatus,
                    UnlimitedStock = item.UnlimitedStock,
                    Stock = item.Stock,
                    Multi = item.Multi
                };
                db.Products.Add(product);
                inserted++;
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        await cache.RemoveAsync(GetProductsQueryHandler.ActiveProductsCacheKey, cancellationToken);

        return new SyncProductsResult(inserted, updated, items.Count);
    }

    private static string ToTitleCase(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return value;
        return System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(value.ToLowerInvariant());
    }
}
