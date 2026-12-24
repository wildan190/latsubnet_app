namespace LatsubnetBackend.Domain.Entities;

/// <summary>
/// Audit log setiap request yang masuk ke Open API partner (route /api/v1/open/* dan /api/v2/open/*).
/// Menyimpan "transaksi API": partner mana, endpoint apa, request/response, status,
/// latency, dan IP klien. Terpisah dari TransactionLog supaya log teknis API tidak
/// mencampuri riwayat fulfilmen order internal.
/// </summary>
public class ApiRequestLog
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid? UserId { get; set; } // partner (User dengan Role "Partner")
    public User? User { get; set; }
    public Guid? ApiKeyId { get; set; } // API Key yang dipakai saat request
    public string PartnerName { get; set; } = string.Empty;

    public string Method { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;
    public string? QueryString { get; set; }
    public string? RefId { get; set; } // RefId idempotency dari partner (bila dikirim)
    public string? RequestBody { get; set; }

    public int StatusCode { get; set; }
    public string? ResponseBody { get; set; }
    public string? IpAddress { get; set; }
    public long DurationMs { get; set; }
    public bool IsError { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
