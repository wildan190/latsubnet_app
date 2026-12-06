using LatsubnetBackend.Application.Common.Interfaces;
using LatsubnetBackend.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace LatsubnetBackend.Infrastructure.Persistence;

public static class DbSeeder
{
    public static async Task SeedAsync(
        AppDbContext db,
        IDigiflazzService? digiflazzService = null,
        ILogger? logger = null,
        CancellationToken cancellationToken = default)
    {
        if (!await db.Users.AnyAsync(cancellationToken))
        {
            var admin = new User
            {
                FullName = "Admin Latsubnet",
                Email = "admin@latsubnet.id",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("Admin123!"),
                PhoneNumber = "081234567890",
                Role = "Admin",
                IsActive = true
            };

            var buyer = new User
            {
                FullName = "Budi Gamer",
                Email = "buyer@latsubnet.id",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("Buyer123!"),
                PhoneNumber = "081298765432",
                Role = "Buyer",
                IsActive = true
            };

            db.Users.AddRange(admin, buyer);
            await db.SaveChangesAsync(cancellationToken);
        }

        // Katalog & stok diambil langsung dari Digiflazz (bukan produk lokal manual)
        if (!await db.Products.AnyAsync(cancellationToken) && digiflazzService is not null)
        {
            try
            {
                const decimal defaultMarkup = 1500m;
                var prepaid = await digiflazzService.GetPriceListAsync("prepaid", cancellationToken);
                List<DigiflazzPriceItem> pasca = [];
                try { pasca = await digiflazzService.GetPriceListAsync("pasca", cancellationToken); } catch { }
                var items = prepaid.Concat(pasca).ToList();

                foreach (var item in items)
                {
                    var sku = item.BuyerSkuCode.Trim().ToUpperInvariant();
                    if (string.IsNullOrEmpty(sku)) continue;

                    db.Products.Add(new Product
                    {
                        BuyerSkuCode = sku,
                        Name = item.ProductName,
                        Category = string.IsNullOrWhiteSpace(item.Brand)
                            ? item.Category
                            : System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(item.Brand.ToLowerInvariant()),
                        Brand = item.Brand,
                        Type = item.Type,
                        Description = item.Description,
                        BasePrice = item.Price,
                        SellingPrice = item.Price + defaultMarkup,
                        IsActive = item.BuyerProductStatus && item.SellerProductStatus,
                        UnlimitedStock = item.UnlimitedStock,
                        Stock = item.Stock,
                        Multi = item.Multi
                    });
                }

                await db.SaveChangesAsync(cancellationToken);
                logger?.LogInformation("Initial product stock synced from Digiflazz: {Count} products.", items.Count);
            }
            catch (Exception ex)
            {
                logger?.LogWarning(ex, "Gagal sinkronisasi stok awal dari Digiflazz. Jalankan Sync dari Admin Panel setelah API key siap.");
            }
        }
    }
}
