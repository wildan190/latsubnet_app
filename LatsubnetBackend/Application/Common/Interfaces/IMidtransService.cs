namespace LatsubnetBackend.Application.Common.Interfaces;

public record MidtransSnapResult(
    bool Success,
    string? Token,
    string? RedirectUrl,
    string Message,
    string? RawJson = null);

public record MidtransRefundResult(
    bool Success,
    string? RefundKey,
    string Message,
    string? RawJson = null);

public interface IMidtransService
{
    Task<MidtransSnapResult> CreateSnapTransactionAsync(
        string orderCode,
        decimal amount,
        string productName,
        string? customerEmail,
        string? customerPhone,
        string paymentMethod,
        string notificationUrl,
        CancellationToken cancellationToken = default);

    Task<MidtransRefundResult> RefundTransactionAsync(
        string orderCode,
        decimal amount,
        string reason,
        CancellationToken cancellationToken = default);

    bool VerifyNotificationSignature(string orderId, string statusCode, string grossAmount, string signatureKey);
}
