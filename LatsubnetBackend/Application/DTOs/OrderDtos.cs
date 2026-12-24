namespace LatsubnetBackend.Application.DTOs;

public record TransactionLogDto(
    Guid Id,
    string EventType,
    string Source,
    string Status,
    string Message,
    string? PayloadJson,
    DateTime CreatedAt);

public record OrderDto(
    Guid Id,
    string OrderCode,
    Guid? UserId,
    Guid ProductId,
    string BuyerSkuCode,
    string ProductName,
    string CustomerNo,
    string CustomerEmail,
    string? CustomerPhone,
    decimal BasePrice,
    decimal Amount,
    string? VoucherCode,
    decimal DiscountAmount,
    string PaymentMethod,
    string PaymentGateway,
    string PaymentStatus,
    string? MidtransSnapToken,
    string? MidtransRedirectUrl,
    string? PartnerRefId,
    string? DigiflazzRefId,
    string DigiflazzStatus,
    string? DigiflazzSn,
    string? DigiflazzMessage,
    DateTime CreatedAt,
    DateTime? PaidAt,
    DateTime? CompletedAt,
    List<TransactionLogDto>? Logs = null);

public record WebhookConfigDto(
    string PublicBaseUrl,
    string MidtransPaymentNotificationUrl,
    string DigiflazzWebhookUrl,
    string MidtransClientKey,
    bool MidtransUseSandboxSimulator,
    bool DigiflazzUseSandboxSimulator,
    bool MidtransIsProduction = false);
