using LatsubnetBackend.Application.Common.Interfaces;
using LatsubnetBackend.Domain.Entities;
using LatsubnetBackend.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace LatsubnetBackend.Infrastructure.Persistence;

public static class DbSeeder
{
    public static async Task SeedAsync(
        AppDbContext db,
        IDigiflazzService? digiflazzService = null,
        ILogger? logger = null,
        string? seedAdminPhoneNumber = null,
        string? seedAdminPassword = null,
        CancellationToken cancellationToken = default)
    {
        var seededAdmin = await db.Users.FirstOrDefaultAsync(
            user => user.Email == "admin@latsubnet.id" && user.Role == "Admin",
            cancellationToken);
        var adminPasswordChanged = seededAdmin is not null &&
            !string.IsNullOrWhiteSpace(seedAdminPassword) &&
            (string.IsNullOrWhiteSpace(seededAdmin.PasswordHash) ||
             !BCrypt.Net.BCrypt.Verify(seedAdminPassword, seededAdmin.PasswordHash));
        if (adminPasswordChanged)
        {
            seededAdmin!.PasswordHash = BCrypt.Net.BCrypt.HashPassword(seedAdminPassword!);
        }

        if (!string.IsNullOrWhiteSpace(seedAdminPhoneNumber))
        {
            if (!WhatsAppPhoneNumber.TryNormalize(seedAdminPhoneNumber, out var normalizedPhone))
            {
                throw new InvalidOperationException("SeedAdmin:PhoneNumber harus nomor WhatsApp yang valid dari negara yang didukung.");
            }

            var phoneVariants = WhatsAppPhoneNumber.LegacyVariants(normalizedPhone);
            var phoneIsAlreadyAssigned = await db.Users.AnyAsync(
                user =>
                    user.Id != (seededAdmin == null ? Guid.Empty : seededAdmin.Id) &&
                    (user.PhoneNumberNormalized == normalizedPhone ||
                     user.PhoneNumber == phoneVariants[0] ||
                     user.PhoneNumber == phoneVariants[1] ||
                     user.PhoneNumber == phoneVariants[2]),
                cancellationToken);
            if (phoneIsAlreadyAssigned)
            {
                throw new InvalidOperationException("SeedAdmin:PhoneNumber sudah dipakai akun lain.");
            }

            if (seededAdmin is null)
            {
                seededAdmin = new User
                {
                    FullName = "Admin Latsubnet",
                    Email = "admin@latsubnet.id",
                    PasswordHash = string.IsNullOrWhiteSpace(seedAdminPassword)
                        ? null
                        : BCrypt.Net.BCrypt.HashPassword(seedAdminPassword),
                    PhoneNumber = $"+{normalizedPhone}",
                    PhoneNumberNormalized = normalizedPhone,
                    Role = "Admin",
                    IsActive = true
                };
                db.Users.Add(seededAdmin);
            }
            else
            {
                seededAdmin.PhoneNumber = $"+{normalizedPhone}";
                seededAdmin.PhoneNumberNormalized = normalizedPhone;
                seededAdmin.IsActive = true;
            }

            await db.SaveChangesAsync(cancellationToken);
        }
        else if (seededAdmin is not null &&
                 seededAdmin.PhoneNumber == "081234567890" &&
                 seededAdmin.PhoneNumberNormalized is null)
        {
            seededAdmin.IsActive = false;
            await db.SaveChangesAsync(cancellationToken);
            logger?.LogWarning(
                "The seeded admin account is disabled because SeedAdmin:PhoneNumber is not configured.");
        }
        else if (seededAdmin is null && string.IsNullOrWhiteSpace(seedAdminPhoneNumber))
        {
            logger?.LogWarning(
                "No admin account was seeded. Configure SeedAdmin:PhoneNumber to create one.");
        }

        if (adminPasswordChanged)
        {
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
