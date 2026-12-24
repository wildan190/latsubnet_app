namespace LatsubnetBackend.Application.Common.Interfaces;

/// <summary>
/// Payload callback yang dikirim ke webhook milik partner saat status order mencapai
/// kondisi final (Success / Failed). Partner memverifikasi header X-Callback-Signature
/// (HMAC-SHA256 atas body mentah memakai CallbackSecret miliknya).
/// </summary>
public record PartnerWebhookPayload(
    string Event,          // "order.success" atau "order.failed"
    string? RefId,         // RefId idempotency yang dikirim partner (bila ada)
    string OrderCode,      // OrderCode internal kita
    string Sku,
    string CustomerNo,
    string Status,         // "Success" / "Failed"
    string? Sn,
    string Message,
    decimal Amount,
    DateTime Timestamp);

/// <summary>
/// Mengirim callback HTTP ke aplikasi client (partner) saat order partner selesai,
/// supaya partner tidak perlu melakukan polling status.
/// </summary>
public interface IPartnerWebhookService
{
    Task DispatchOrderStatusAsync(
        PartnerWebhookPayload payload,
        string callbackUrl,
        string? callbackSecret,
        CancellationToken cancellationToken = default);
}
