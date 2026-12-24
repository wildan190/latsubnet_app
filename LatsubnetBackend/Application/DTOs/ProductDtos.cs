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
    bool? IsGlobal,
    DateTime UpdatedAt);

/// <summary>
/// Katalog produk versi partner Open API. Sengaja TIDAK memuat BasePrice/ProfitMargin
/// (harga modal) agar margin internal tidak bocor ke aplikasi client.
/// </summary>
public record PartnerProductDto(
    string Sku,
    string Name,
    string Category,
    string Brand,
    string Type,
    decimal Price,
    bool IsActive,
    bool UnlimitedStock,
    int Stock,
    bool Multi,
    string? Description,
    string? InputHint,
    string? InputPattern,
    bool? IsGlobal,
    DateTime UpdatedAt);
