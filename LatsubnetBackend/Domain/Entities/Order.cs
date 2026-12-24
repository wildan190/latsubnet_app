namespace LatsubnetBackend.Domain.Entities;

public class Order
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string OrderCode { get; set; } = string.Empty;
    public Guid? UserId { get; set; }
    public User? User { get; set; }

    public Guid ProductId { get; set; }
    public Product? Product { get; set; }

    public string BuyerSkuCode { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public string CustomerNo { get; set; } = string.Empty; // Game ID / Phone / Meter No
    public string CustomerEmail { get; set; } = string.Empty;
    public string? CustomerPhone { get; set; }

    public decimal BasePrice { get; set; }
    public decimal Amount { get; set; }

    public string? VoucherCode { get; set; }
    public decimal DiscountAmount { get; set; }

    public string PaymentMethod { get; set; } = "QRIS";
    public string PaymentGateway { get; set; } = "Midtrans";
    public string PaymentStatus { get; set; } = "Pending"; // Pending, Paid, Failed, Expired
    public string? MidtransSnapToken { get; set; }
    public string? MidtransRedirectUrl { get; set; }

    public string? PartnerRefId { get; set; } // RefId idempotency dari partner Open API (bila ada)
    public string? DigiflazzRefId { get; set; }
    public string DigiflazzStatus { get; set; } = "Pending"; // Pending, Processing, Success, Failed
    public string? DigiflazzSn { get; set; }
    public string? DigiflazzMessage { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? PaidAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<TransactionLog> TransactionLogs { get; set; } = [];
}
