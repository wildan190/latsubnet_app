namespace LatsubnetBackend.Application.DTOs;

public record WalletTransactionDto(
    Guid Id,
    string Type,
    decimal Amount,
    decimal BalanceAfter,
    string ReferenceCode,
    string Status,
    string? PaymentMethod,
    string? MidtransSnapToken,
    string? MidtransRedirectUrl,
    string Description,
    DateTime CreatedAt);

public record WalletSummaryDto(
    decimal Balance,
    List<WalletTransactionDto> Transactions);
