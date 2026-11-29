namespace LatsubnetBackend.Domain.Entities;

public class TransactionLog
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OrderId { get; set; }
    public Order? Order { get; set; }

    public string EventType { get; set; } = string.Empty; // OrderCreated, MidtransWebhook, DigiflazzBalanceCheck, DigiflazzOrderSent, DigiflazzWebhook, Error
    public string Source { get; set; } = "System"; // System, Midtrans, Digiflazz, Admin
    public string Status { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string? PayloadJson { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
