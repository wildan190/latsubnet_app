namespace LatsubnetBackend.Domain.Entities;

public class ApiKey
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public User? User { get; set; }

    public string Name { get; set; } = string.Empty;
    public string KeyPrefix { get; set; } = string.Empty; // e.g. "lsub_live_a1b2"
    public string KeyHash { get; set; } = string.Empty; // SHA-256 hex
    public bool IsActive { get; set; } = true;
    public DateTime? LastUsedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
