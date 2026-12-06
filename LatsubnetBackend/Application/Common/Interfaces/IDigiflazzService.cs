using System.Text.Json;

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
    string? Description,
    string? SellerName = null,
    string? StartCutOff = null,
    string? EndCutOff = null,
    decimal? Admin = null,
    decimal? Commission = null);

public record DigiflazzOrderResult(
    bool Success,
    string Status, // Pending, Sukses, Gagal
    string? Sn,
    string Message,
    string? Rc = null,
    decimal? Price = null,
    decimal? BuyerLastSaldo = null,
    string? RawJson = null);

public record DigiflazzPostpaidInquiryResult(
    bool Success,
    string RefId,
    string CustomerNo,
    string? CustomerName,
    string BuyerSkuCode,
    decimal Admin,
    decimal Price,
    decimal SellingPrice,
    string Status,
    string Rc,
    string Message,
    string? Periode = null,
    JsonElement? Desc = null,
    string? RawJson = null);

public record DigiflazzPlnInquiryResult(
    bool Success,
    string Status,
    string Rc,
    string Message,
    string CustomerNo,
    string? MeterNo = null,
    string? SubscriberId = null,
    string? Name = null,
    string? SegmentPower = null,
    string? RawJson = null);

public record DigiflazzDepositResult(
    bool Success,
    string Rc,
    string Bank,
    string PaymentMethod,
    string AccountNo,
    string Notes,
    decimal Amount,
    string Message,
    string? RawJson = null);

public interface IDigiflazzService
{
    Task<DigiflazzBalanceResult> CheckBalanceAsync(CancellationToken cancellationToken = default);
    Task<List<DigiflazzPriceItem>> GetPriceListAsync(string cmd = "prepaid", CancellationToken cancellationToken = default);
    Task<DigiflazzOrderResult> CreateTransactionAsync(string buyerSkuCode, string customerNo, string refId, decimal? maxPrice = null, string? cbUrl = null, CancellationToken cancellationToken = default);
    Task<DigiflazzPostpaidInquiryResult> InquirePostpaidAsync(string buyerSkuCode, string customerNo, string refId, CancellationToken cancellationToken = default);
    Task<DigiflazzOrderResult> PayPostpaidAsync(string buyerSkuCode, string customerNo, string refId, CancellationToken cancellationToken = default);
    Task<DigiflazzOrderResult> CheckTransactionStatusAsync(string buyerSkuCode, string customerNo, string refId, bool isPostpaid = false, CancellationToken cancellationToken = default);
    Task<DigiflazzPlnInquiryResult> InquiryPlnAsync(string customerNo, CancellationToken cancellationToken = default);
    Task<DigiflazzDepositResult> RequestDepositAsync(decimal amount, string bank, string ownerName, CancellationToken cancellationToken = default);
    bool VerifyWebhookSignature(string payloadBody, string? signatureHeader);
}
