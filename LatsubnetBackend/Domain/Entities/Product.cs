namespace LatsubnetBackend.Domain.Entities;

public class Product
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string BuyerSkuCode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty; // e.g., "Mobile Legends", "Free Fire", "Pulsa", "PLN"
    public string Brand { get; set; } = string.Empty;
    public string Type { get; set; } = "Umum";
    public string? Description { get; set; }
    public decimal BasePrice { get; set; }
    public decimal SellingPrice { get; set; }
    public decimal ProfitMargin => SellingPrice - BasePrice;
    public bool IsActive { get; set; } = true;
    public bool UnlimitedStock { get; set; } = true;
    public int Stock { get; set; } = 0;
    public bool Multi { get; set; } = true;
    public string? InputHint { get; set; } // e.g., "Masukkan User ID + Zone ID (contoh: 12345678(1234))"
    public string? InputPattern { get; set; } // Optional regex for game ID validation
    public bool? IsGlobal { get; set; } // Varian Mobile Legends: true = Global, false = Lokal, null = belum diset
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<Order> Orders { get; set; } = [];
}
