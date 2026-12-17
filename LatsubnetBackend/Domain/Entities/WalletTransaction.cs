namespace LatsubnetBackend.Domain.Entities;

public class WalletTransaction
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public User? User { get; set; }

    public string Type { get; set; } = "TopUp"; // TopUp, Debit, Refund
    public decimal Amount { get; set; } // + for TopUp/Refund, - for Debit
    public decimal BalanceAfter { get; set; }
    public string ReferenceCode { get; set; } = string.Empty; // TOPUP-... or PPOB-...
    public string Status { get; set; } = "Pending"; // Pending, Success, Failed, Expired
    public string? PaymentMethod { get; set; }
    public string? MidtransSnapToken { get; set; }
    public string? MidtransRedirectUrl { get; set; }
    public string Description { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
