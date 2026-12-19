namespace LatsubnetBackend.Domain.Entities;

public class Voucher
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Code { get; set; } = string.Empty;
    public string? Description { get; set; }

    public string DiscountType { get; set; } = "Percentage"; // "Percentage" or "Fixed"
    public decimal DiscountValue { get; set; } // 10 = 10% or 5000 = Rp 5.000
    public decimal? MaxDiscount { get; set; } // cap for percentage type

    public decimal MinPurchase { get; set; } = 0m;
    public int? UsageLimit { get; set; } // null = unlimited
    public int UsedCount { get; set; } = 0;
    public int PerUserLimit { get; set; } = 1; // 0 = unlimited per user

    public DateTime? StartAt { get; set; }
    public DateTime? EndAt { get; set; }
    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
