using LatsubnetBackend.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace LatsubnetBackend.Infrastructure.Persistence;

public static class DbSeeder
{
    public static async Task SeedAsync(AppDbContext db, CancellationToken cancellationToken = default)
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

        if (!await db.Products.AnyAsync(cancellationToken))
        {
            var products = new List<Product>
            {
                new()
                {
                    BuyerSkuCode = "ML86",
                    Name = "Mobile Legends 86 Diamonds (78 + 8 Bonus)",
                    Category = "Mobile Legends",
                    Brand = "MOBILE LEGENDS",
                    Type = "Umum",
                    Description = "Top up resmi 86 Diamonds Mobile Legends Bang Bang. Proses instan 1-5 detik.",
                    BasePrice = 19500,
                    SellingPrice = 21500,
                    IsActive = true,
                    UnlimitedStock = true,
                    InputHint = "Masukkan User ID & Zone ID (contoh: 123456781234)",
                    InputPattern = @"^\d{6,15}$"
                },
                new()
                {
                    BuyerSkuCode = "ML172",
                    Name = "Mobile Legends 172 Diamonds (156 + 16 Bonus)",
                    Category = "Mobile Legends",
                    Brand = "MOBILE LEGENDS",
                    Type = "Umum",
                    Description = "Top up resmi 172 Diamonds Mobile Legends Bang Bang.",
                    BasePrice = 38900,
                    SellingPrice = 42500,
                    IsActive = true,
                    UnlimitedStock = true,
                    InputHint = "Masukkan User ID & Zone ID (contoh: 123456781234)",
                    InputPattern = @"^\d{6,15}$"
                },
                new()
                {
                    BuyerSkuCode = "MLWDP",
                    Name = "Mobile Legends Weekly Diamond Pass",
                    Category = "Mobile Legends",
                    Brand = "MOBILE LEGENDS",
                    Type = "Umum",
                    Description = "Weekly Diamond Pass resmi langsung masuk ke akun.",
                    BasePrice = 26500,
                    SellingPrice = 29000,
                    IsActive = true,
                    UnlimitedStock = true,
                    InputHint = "Masukkan User ID & Zone ID (contoh: 123456781234)",
                    InputPattern = @"^\d{6,15}$"
                },
                new()
                {
                    BuyerSkuCode = "FF70",
                    Name = "Free Fire 70 Diamonds",
                    Category = "Free Fire",
                    Brand = "FREE FIRE",
                    Type = "Umum",
                    Description = "Top up 70 Diamonds Free Fire resmi via Player ID.",
                    BasePrice = 9200,
                    SellingPrice = 10500,
                    IsActive = true,
                    UnlimitedStock = true,
                    InputHint = "Masukkan Player ID Free Fire (contoh: 1234567890)",
                    InputPattern = @"^\d{6,12}$"
                },
                new()
                {
                    BuyerSkuCode = "FF140",
                    Name = "Free Fire 140 Diamonds",
                    Category = "Free Fire",
                    Brand = "FREE FIRE",
                    Type = "Umum",
                    Description = "Top up 140 Diamonds Free Fire resmi via Player ID.",
                    BasePrice = 18400,
                    SellingPrice = 20500,
                    IsActive = true,
                    UnlimitedStock = true,
                    InputHint = "Masukkan Player ID Free Fire (contoh: 1234567890)",
                    InputPattern = @"^\d{6,12}$"
                },
                new()
                {
                    BuyerSkuCode = "VAL475",
                    Name = "Valorant 475 Points",
                    Category = "Valorant",
                    Brand = "VALORANT",
                    Type = "Umum",
                    Description = "Top up Valorant Points region Indonesia.",
                    BasePrice = 49000,
                    SellingPrice = 53500,
                    IsActive = true,
                    UnlimitedStock = true,
                    InputHint = "Masukkan Riot ID (contoh: Player#ID1)",
                    InputPattern = @"^[A-Za-z0-9_ ]+#[A-Za-z0-9]{2,8}$"
                },
                new()
                {
                    BuyerSkuCode = "TSEL10",
                    Name = "Pulsa Telkomsel 10.000",
                    Category = "Pulsa",
                    Brand = "TELKOMSEL",
                    Type = "Umum",
                    Description = "Pulsa reguler Telkomsel 10.000 menambah masa aktif.",
                    BasePrice = 10150,
                    SellingPrice = 11500,
                    IsActive = true,
                    UnlimitedStock = true,
                    InputHint = "Masukkan Nomor HP (contoh: 081234567890)",
                    InputPattern = @"^08\d{8,12}$"
                },
                new()
                {
                    BuyerSkuCode = "PLN20",
                    Name = "Token Listrik PLN 20.000",
                    Category = "PLN",
                    Brand = "PLN",
                    Type = "Umum",
                    Description = "Token listrik prabayar PLN nominal 20.000.",
                    BasePrice = 20100,
                    SellingPrice = 21500,
                    IsActive = true,
                    UnlimitedStock = true,
                    InputHint = "Masukkan ID Pelanggan / No. Meter (11-12 digit)",
                    InputPattern = @"^\d{11,12}$"
                }
            };

            db.Products.AddRange(products);
            await db.SaveChangesAsync(cancellationToken);
        }
    }
}
