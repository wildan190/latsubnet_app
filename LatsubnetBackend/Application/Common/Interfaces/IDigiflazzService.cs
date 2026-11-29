namespace LatsubnetBackend.Application.Common.Interfaces;

public record DigiflazzBalanceResult(bool Success, decimal Balance, string Message, string? RawJson = null);

public record DigiflazzPriceItem(
    string BuyerSkuCode,
    string ProductName,
    string Category,
    string Brand,
    string Type,
    decimal Price,
    bool BuyerProductStatus,
    bool SellerProductStatus,
    bool UnlimitedStock,
    int Stock,
    bool Multi,
    string? Description);

public record DigiflazzOrderResult(
    bool Success,
    string Status, // Pending, Sukses, Gagal
    string? Sn,
    string Message,
    string? RawJson = null);

public interface IDigiflazzService
{
    Task<DigiflazzBalanceResult> CheckBalanceAsync(CancellationToken cancellationToken = default);
    Task<List<DigiflazzPriceItem>> GetPriceListAsync(CancellationToken cancellationToken = default);
    Task<DigiflazzOrderResult> CreateTransactionAsync(string buyerSkuCode, string customerNo, string refId, CancellationToken cancellationToken = default);
    bool VerifyWebhookSignature(string payloadBody, string? signatureHeader);
}
