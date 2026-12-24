using LatsubnetBackend.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace LatsubnetBackend.Infrastructure.Persistence;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<TransactionLog> TransactionLogs => Set<TransactionLog>();
    public DbSet<WalletTransaction> WalletTransactions => Set<WalletTransaction>();
    public DbSet<ApiKey> ApiKeys => Set<ApiKey>();
    public DbSet<Voucher> Vouchers => Set<Voucher>();
    public DbSet<ApiRequestLog> ApiRequestLogs => Set<ApiRequestLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<User>(entity =>
        {
            entity.ToTable("users");
            entity.HasKey(u => u.Id);
            entity.HasIndex(u => u.Email).IsUnique();
            entity.HasIndex(u => u.PhoneNumberNormalized).IsUnique();
            entity.Property(u => u.FullName).HasMaxLength(150).IsRequired();
            entity.Property(u => u.Email).HasMaxLength(180);
            entity.Property(u => u.PasswordHash).HasMaxLength(255);
            entity.Property(u => u.PhoneNumber).HasMaxLength(30);
            entity.Property(u => u.PhoneNumberNormalized).HasMaxLength(20);
            entity.Property(u => u.Role).HasMaxLength(20).IsRequired();
            entity.Property(u => u.Balance).HasPrecision(18, 2);
            entity.Property(u => u.CallbackUrl).HasMaxLength(500);
            entity.Property(u => u.CallbackSecret).HasMaxLength(100);
        });

        modelBuilder.Entity<Product>(entity =>
        {
            entity.ToTable("products");
            entity.HasKey(p => p.Id);
            entity.HasIndex(p => p.BuyerSkuCode).IsUnique();
            entity.HasIndex(p => p.Category);
            entity.Property(p => p.BuyerSkuCode).HasMaxLength(64).IsRequired();
            entity.Property(p => p.Name).HasMaxLength(200).IsRequired();
            entity.Property(p => p.Category).HasMaxLength(100).IsRequired();
            entity.Property(p => p.Brand).HasMaxLength(100).IsRequired();
            entity.Property(p => p.Type).HasMaxLength(50).IsRequired();
            entity.Property(p => p.Description).HasMaxLength(500);
            entity.Property(p => p.BasePrice).HasPrecision(18, 2);
            entity.Property(p => p.SellingPrice).HasPrecision(18, 2);
            entity.Property(p => p.InputHint).HasMaxLength(250);
            entity.Property(p => p.InputPattern).HasMaxLength(150);
            entity.Ignore(p => p.ProfitMargin);
        });

        modelBuilder.Entity<Order>(entity =>
        {
            entity.ToTable("orders");
            entity.HasKey(o => o.Id);
            entity.HasIndex(o => o.OrderCode).IsUnique();
            entity.HasIndex(o => o.DigiflazzRefId);
            entity.HasIndex(o => o.CreatedAt);
            entity.Property(o => o.OrderCode).HasMaxLength(64).IsRequired();
            entity.Property(o => o.BuyerSkuCode).HasMaxLength(64).IsRequired();
            entity.Property(o => o.ProductName).HasMaxLength(200).IsRequired();
            entity.Property(o => o.CustomerNo).HasMaxLength(100).IsRequired();
            entity.Property(o => o.CustomerEmail).HasMaxLength(180).IsRequired();
            entity.Property(o => o.CustomerPhone).HasMaxLength(30);
            entity.Property(o => o.BasePrice).HasPrecision(18, 2);
            entity.Property(o => o.Amount).HasPrecision(18, 2);
            entity.Property(o => o.VoucherCode).HasMaxLength(50);
            entity.Property(o => o.DiscountAmount).HasPrecision(18, 2);
            entity.Property(o => o.PaymentMethod).HasMaxLength(50).IsRequired();
            entity.Property(o => o.PaymentGateway).HasMaxLength(50).IsRequired();
            entity.Property(o => o.PaymentStatus).HasMaxLength(30).IsRequired();
            entity.Property(o => o.MidtransSnapToken).HasMaxLength(255);
            entity.Property(o => o.MidtransRedirectUrl).HasMaxLength(500);
            entity.Property(o => o.PartnerRefId).HasMaxLength(100);
            entity.Property(o => o.DigiflazzRefId).HasMaxLength(100);
            entity.Property(o => o.DigiflazzStatus).HasMaxLength(30).IsRequired();
            entity.Property(o => o.DigiflazzSn).HasMaxLength(255);
            entity.Property(o => o.DigiflazzMessage).HasMaxLength(500);

            // Idempotency partner: satu RefId unik per akun partner (NULL diabaikan oleh MySQL).
            entity.HasIndex(o => new { o.UserId, o.PartnerRefId }).IsUnique();

            entity.HasOne(o => o.User)
                .WithMany(u => u.Orders)
                .HasForeignKey(o => o.UserId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(o => o.Product)
                .WithMany(p => p.Orders)
                .HasForeignKey(o => o.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<TransactionLog>(entity =>
        {
            entity.ToTable("transaction_logs");
            entity.HasKey(l => l.Id);
            entity.HasIndex(l => l.OrderId);
            entity.HasIndex(l => l.CreatedAt);
            entity.Property(l => l.EventType).HasMaxLength(60).IsRequired();
            entity.Property(l => l.Source).HasMaxLength(40).IsRequired();
            entity.Property(l => l.Status).HasMaxLength(40).IsRequired();
            entity.Property(l => l.Message).HasMaxLength(500).IsRequired();
            entity.Property(l => l.PayloadJson).HasColumnType("longtext");

            entity.HasOne(l => l.Order)
                .WithMany(o => o.TransactionLogs)
                .HasForeignKey(l => l.OrderId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<WalletTransaction>(entity =>
        {
            entity.ToTable("wallet_transactions");
            entity.HasKey(w => w.Id);
            entity.HasIndex(w => w.ReferenceCode);
            entity.HasIndex(w => w.UserId);
            entity.HasIndex(w => w.CreatedAt);
            entity.Property(w => w.Type).HasMaxLength(20).IsRequired();
            entity.Property(w => w.Amount).HasPrecision(18, 2);
            entity.Property(w => w.BalanceAfter).HasPrecision(18, 2);
            entity.Property(w => w.ReferenceCode).HasMaxLength(64).IsRequired();
            entity.Property(w => w.Status).HasMaxLength(30).IsRequired();
            entity.Property(w => w.PaymentMethod).HasMaxLength(50);
            entity.Property(w => w.MidtransSnapToken).HasMaxLength(255);
            entity.Property(w => w.MidtransRedirectUrl).HasMaxLength(500);
            entity.Property(w => w.Description).HasMaxLength(500).IsRequired();

            entity.HasOne(w => w.User)
                .WithMany(u => u.WalletTransactions)
                .HasForeignKey(w => w.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ApiKey>(entity =>
        {
            entity.ToTable("api_keys");
            entity.HasKey(k => k.Id);
            entity.HasIndex(k => k.KeyHash).IsUnique();
            entity.HasIndex(k => k.UserId);
            entity.Property(k => k.Name).HasMaxLength(100).IsRequired();
            entity.Property(k => k.KeyPrefix).HasMaxLength(32).IsRequired();
            entity.Property(k => k.KeyHash).HasMaxLength(64).IsRequired();

            entity.HasOne(k => k.User)
                .WithMany(u => u.ApiKeys)
                .HasForeignKey(k => k.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Voucher>(entity =>
        {
            entity.ToTable("vouchers");
            entity.HasKey(v => v.Id);
            entity.HasIndex(v => v.Code).IsUnique();
            entity.Property(v => v.Code).HasMaxLength(50).IsRequired();
            entity.Property(v => v.Description).HasMaxLength(300);
            entity.Property(v => v.DiscountType).HasMaxLength(20).IsRequired();
            entity.Property(v => v.DiscountValue).HasPrecision(18, 2);
            entity.Property(v => v.MaxDiscount).HasPrecision(18, 2);
            entity.Property(v => v.MinPurchase).HasPrecision(18, 2);
        });

        modelBuilder.Entity<ApiRequestLog>(entity =>
        {
            entity.ToTable("api_request_logs");
            entity.HasKey(l => l.Id);
            entity.HasIndex(l => l.UserId);
            entity.HasIndex(l => l.ApiKeyId);
            entity.HasIndex(l => l.CreatedAt);
            entity.Property(l => l.PartnerName).HasMaxLength(150);
            entity.Property(l => l.Method).HasMaxLength(10).IsRequired();
            entity.Property(l => l.Path).HasMaxLength(300).IsRequired();
            entity.Property(l => l.QueryString).HasMaxLength(500);
            entity.Property(l => l.RefId).HasMaxLength(100);
            entity.Property(l => l.RequestBody).HasColumnType("longtext");
            entity.Property(l => l.ResponseBody).HasColumnType("longtext");
            entity.Property(l => l.IpAddress).HasMaxLength(64);

            entity.HasOne(l => l.User)
                .WithMany()
                .HasForeignKey(l => l.UserId)
                .OnDelete(DeleteBehavior.SetNull);
        });
    }
}
