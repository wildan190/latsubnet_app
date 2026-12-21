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
        var prepaidItems = await digiflazzService.GetPriceListAsync("prepaid", cancellationToken);
        List<DigiflazzPriceItem> pascaItems = [];
        try
        {
            pascaItems = await digiflazzService.GetPriceListAsync("pasca", cancellationToken);
        }
        catch
        {
            // Beberapa akun Digiflazz hanya mengaktifkan prepaid; abaikan jika pasca tidak tersedia
        }

        var items = prepaidItems.Concat(pascaItems).ToList();
        var existingBySku = await db.Products.ToDictionaryAsync(p => p.BuyerSkuCode, cancellationToken);

        int inserted = 0;
        int updated = 0;
        var fetchedSkus = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var item in items)
        {
            var sku = item.BuyerSkuCode.Trim().ToUpperInvariant();
            if (string.IsNullOrEmpty(sku)) continue;
            fetchedSkus.Add(sku);

            var (defaultHint, defaultPattern) = InferInputGuide(item.Brand, item.Category);

            if (existingBySku.TryGetValue(sku, out var existing))
            {
                existing.Name = item.ProductName;
                existing.Category = string.IsNullOrWhiteSpace(item.Brand) ? item.Category : ToTitleCase(item.Brand);
                existing.Brand = item.Brand;
                existing.Type = item.Type;
                existing.Description = item.Description;
                existing.BasePrice = item.Price;
                if (existing.SellingPrice < item.Price)
                {
                    existing.SellingPrice = item.Price + request.MarkupAmount;
                }
                existing.IsActive = item.BuyerProductStatus && item.SellerProductStatus;
                existing.UnlimitedStock = item.UnlimitedStock;
                existing.Stock = item.Stock;
                existing.Multi = item.Multi;
                if (string.IsNullOrWhiteSpace(existing.InputHint)) existing.InputHint = defaultHint;
                if (string.IsNullOrWhiteSpace(existing.InputPattern)) existing.InputPattern = defaultPattern;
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
                    Multi = item.Multi,
                    InputHint = defaultHint,
                    InputPattern = defaultPattern
                };
                db.Products.Add(product);
                existingBySku[sku] = product;
                inserted++;
            }
        }

        // Bersihkan / nonaktifkan produk lama (misal sisa dummy) yang tidak ada di katalog Digiflazz
        if (fetchedSkus.Count > 0)
        {
            var staleProducts = existingBySku.Values
                .Where(p => !fetchedSkus.Contains(p.BuyerSkuCode))
                .ToList();

            if (staleProducts.Count > 0)
            {
                var staleIds = staleProducts.Select(p => p.Id).ToList();
                var usedProductIds = await db.Orders
                    .Where(o => staleIds.Contains(o.ProductId))
                    .Select(o => o.ProductId)
                    .Distinct()
                    .ToHashSetAsync(cancellationToken);

                foreach (var stale in staleProducts)
                {
                    if (usedProductIds.Contains(stale.Id))
                    {
                        stale.IsActive = false;
                        stale.UpdatedAt = DateTime.UtcNow;
                    }
                    else
                    {
                        db.Products.Remove(stale);
                    }
                }
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        await cache.RemoveAsync(GetProductsQueryHandler.ProductCatalogCacheKey, cancellationToken);

        return new SyncProductsResult(inserted, updated, items.Count);
    }

    private static string ToTitleCase(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return value;
        return System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(value.ToLowerInvariant());
    }

    private static (string? Hint, string? Pattern) InferInputGuide(string brand, string category)
    {
        var key = $"{brand} {category}".ToUpperInvariant();
        if (key.Contains("MOBILE LEGENDS"))
            return ("Masukkan User ID & Zone ID (contoh: 123456781234)", @"^\d{6,15}$");
        if (key.Contains("FREE FIRE"))
            return ("Masukkan Player ID Free Fire (contoh: 1234567890)", @"^\d{6,12}$");
        if (key.Contains("VALORANT"))
            return ("Masukkan Riot ID (contoh: Player#ID1)", @"^[A-Za-z0-9_ ]+#[A-Za-z0-9]{2,8}$");
        if (key.Contains("PLN"))
            return ("Masukkan ID Pelanggan / No. Meter (11-12 digit)", @"^\d{10,13}$");
        if (key.Contains("PULSA") || key.Contains("DATA") || key.Contains("TELKOMSEL") || key.Contains("INDOSAT") || key.Contains("XL") || key.Contains("AXIS") || key.Contains("TRI"))
            return ("Masukkan Nomor HP (contoh: 081234567890)", @"^08\d{8,12}$");
        return (null, null);
    }
}
