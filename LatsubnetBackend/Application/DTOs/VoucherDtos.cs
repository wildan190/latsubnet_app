namespace LatsubnetBackend.Application.DTOs;

public record VoucherDto(
    Guid Id,
    string Code,
    string? Description,
    string DiscountType,
    decimal DiscountValue,
    decimal? MaxDiscount,
    decimal MinPurchase,
    int? UsageLimit,
    int UsedCount,
    int PerUserLimit,
    DateTime? StartAt,
    DateTime? EndAt,
    bool IsActive,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public record VoucherValidationDto(
    bool Valid,
    string Code,
    decimal DiscountAmount,
    string Message);
