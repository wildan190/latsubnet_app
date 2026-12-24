namespace LatsubnetBackend.Domain.Entities;

public class User
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string FullName { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? PasswordHash { get; set; }
    public string? PhoneNumber { get; set; }
    public string? PhoneNumberNormalized { get; set; }
    public string Role { get; set; } = "Buyer"; // "Admin", "Buyer", atau "Partner"
    public decimal Balance { get; set; } = 0m;
    public bool IsActive { get; set; } = true;

    // Khusus akun partner Open API: URL webhook untuk callback status order (Success/Failed)
    // dan secret HMAC untuk menandatangani payload callback ke aplikasi client.
    public string? CallbackUrl { get; set; }
    public string? CallbackSecret { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<Order> Orders { get; set; } = [];
    public ICollection<WalletTransaction> WalletTransactions { get; set; } = [];
    public ICollection<ApiKey> ApiKeys { get; set; } = [];
}
