namespace LatsubnetBackend.Application.DTOs;

public record ProductDto(
    Guid Id,
    string BuyerSkuCode,
    string Name,
    string Category,
    string Brand,
    string Type,
    string? Description,
    decimal BasePrice,
    decimal SellingPrice,
    decimal ProfitMargin,
    bool IsActive,
    bool UnlimitedStock,
    int Stock,
    bool Multi,
    string? InputHint,
    string? InputPattern,
    string? VariantLabel,
    DateTime UpdatedAt);
