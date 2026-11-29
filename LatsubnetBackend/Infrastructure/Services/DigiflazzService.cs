using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LatsubnetBackend.Application.Common.Interfaces;

namespace LatsubnetBackend.Infrastructure.Services;

public class DigiflazzService(
    HttpClient httpClient,
    IConfiguration configuration,
    ILogger<DigiflazzService> logger) : IDigiflazzService
{
    private string Username => configuration["Digiflazz:Username"] ?? "demo-username";
    private string ApiKey => configuration["Digiflazz:ApiKey"] ?? "demo-api-key";
    private string WebhookSecret => configuration["Digiflazz:WebhookSecret"] ?? "demo-webhook-secret";
    private string BaseUrl => (configuration["Digiflazz:BaseUrl"] ?? "https://api.digiflazz.com/v1").TrimEnd('/');
    private bool UseSandboxSimulator => bool.TryParse(configuration["Digiflazz:UseSandboxSimulator"], out var sim) && sim;

    public async Task<DigiflazzBalanceResult> CheckBalanceAsync(CancellationToken cancellationToken = default)
    {
        if (UseSandboxSimulator)
        {
            return new DigiflazzBalanceResult(
                true,
                5_000_000m,
                "Sandbox Simulator: Saldo Digiflazz aktif Rp 5.000.000",
                "{\"data\":{\"deposit\":5000000}}");
        }

        try
        {
            var sign = ComputeMd5($"{Username}{ApiKey}depo");
            var payload = new { cmd = "deposit", username = Username, sign };
            var response = await httpClient.PostAsJsonAsync($"{BaseUrl}/cek-saldo", payload, cancellationToken);
            var raw = await response.Content.ReadAsStringAsync(cancellationToken);

            using var doc = JsonDocument.Parse(raw);
            if (doc.RootElement.TryGetProperty("data", out var data) && data.TryGetProperty("deposit", out var depositEl))
            {
                var balance = depositEl.GetDecimal();
                return new DigiflazzBalanceResult(true, balance, "Saldo berhasil diambil dari Digiflazz.", raw);
            }

            return new DigiflazzBalanceResult(false, 0, $"Gagal cek saldo Digiflazz: {raw}", raw);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error checking Digiflazz balance");
            return new DigiflazzBalanceResult(false, 0, ex.Message);
        }
    }

    public async Task<List<DigiflazzPriceItem>> GetPriceListAsync(CancellationToken cancellationToken = default)
    {
        if (UseSandboxSimulator)
        {
            return
            [
                new("ML86", "Mobile Legends 86 Diamonds", "Games", "MOBILE LEGENDS", "Umum", 19500, true, true, true, 0, true, "Sandbox Digiflazz ML86"),
                new("ML172", "Mobile Legends 172 Diamonds", "Games", "MOBILE LEGENDS", "Umum", 38900, true, true, true, 0, true, "Sandbox Digiflazz ML172"),
                new("FF70", "Free Fire 70 Diamonds", "Games", "FREE FIRE", "Umum", 9200, true, true, true, 0, true, "Sandbox Digiflazz FF70"),
                new("TSEL10", "Pulsa Telkomsel 10.000", "Pulsa", "TELKOMSEL", "Umum", 10150, true, true, true, 0, true, "Sandbox Digiflazz TSEL10"),
                new("PLN20", "Token PLN 20.000", "PLN", "PLN", "Umum", 20100, true, true, true, 0, true, "Sandbox Digiflazz PLN20")
            ];
        }

        var sign = ComputeMd5($"{Username}{ApiKey}pricelist");
        var payload = new { cmd = "prepaid", username = Username, sign };
        var response = await httpClient.PostAsJsonAsync($"{BaseUrl}/price-list", payload, cancellationToken);
        response.EnsureSuccessStatusCode();

        var raw = await response.Content.ReadAsStringAsync(cancellationToken);
        using var doc = JsonDocument.Parse(raw);
        var items = new List<DigiflazzPriceItem>();

        if (doc.RootElement.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Array)
        {
            foreach (var el in data.EnumerateArray())
            {
                items.Add(new DigiflazzPriceItem(
                    el.GetProperty("buyer_sku_code").GetString() ?? "",
                    el.GetProperty("product_name").GetString() ?? "",
                    el.GetProperty("category").GetString() ?? "",
                    el.GetProperty("brand").GetString() ?? "",
                    el.GetProperty("type").GetString() ?? "Umum",
                    el.GetProperty("price").GetDecimal(),
                    el.GetProperty("buyer_product_status").GetBoolean(),
                    el.GetProperty("seller_product_status").GetBoolean(),
                    el.GetProperty("unlimited_stock").GetBoolean(),
                    el.TryGetProperty("stock", out var s) ? s.GetInt32() : 0,
                    el.TryGetProperty("multi", out var m) && m.GetBoolean(),
                    el.TryGetProperty("desc", out var d) ? d.GetString() : null));
            }
        }

        return items;
    }

    public async Task<DigiflazzOrderResult> CreateTransactionAsync(
        string buyerSkuCode,
        string customerNo,
        string refId,
        CancellationToken cancellationToken = default)
    {
        if (UseSandboxSimulator)
        {
            var simulatedSn = $"SN-SIM-{DateTime.UtcNow:yyyyMMddHHmmss}-{Random.Shared.Next(1000, 9999)}";
            var simJson = JsonSerializer.Serialize(new
            {
                data = new
                {
                    ref_id = refId,
                    customer_no = customerNo,
                    buyer_sku_code = buyerSkuCode,
                    status = "Pending",
                    message = "Transaksi sedang diproses (Sandbox Simulator)",
                    sn = simulatedSn
                }
            });
            return new DigiflazzOrderResult(true, "Pending", simulatedSn, "Pesanan diteruskan ke Digiflazz (Simulator).", simJson);
        }

        try
        {
            var sign = ComputeMd5($"{Username}{ApiKey}{refId}");
            var payload = new
            {
                username = Username,
                buyer_sku_code = buyerSkuCode,
                customer_no = customerNo,
                ref_id = refId,
                sign
            };

            var response = await httpClient.PostAsJsonAsync($"{BaseUrl}/transaction", payload, cancellationToken);
            var raw = await response.Content.ReadAsStringAsync(cancellationToken);

            using var doc = JsonDocument.Parse(raw);
            if (doc.RootElement.TryGetProperty("data", out var data))
            {
                var status = data.TryGetProperty("status", out var st) ? st.GetString() ?? "Pending" : "Pending";
                var message = data.TryGetProperty("message", out var msg) ? msg.GetString() ?? "" : "";
                var sn = data.TryGetProperty("sn", out var snEl) ? snEl.GetString() : null;
                var ok = !string.Equals(status, "Gagal", StringComparison.OrdinalIgnoreCase);

                return new DigiflazzOrderResult(ok, status, sn, message, raw);
            }

            return new DigiflazzOrderResult(false, "Gagal", null, $"Respons Digiflazz tidak valid: {raw}", raw);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error creating Digiflazz transaction for RefId {RefId}", refId);
            return new DigiflazzOrderResult(false, "Gagal", null, ex.Message);
        }
    }

    public bool VerifyWebhookSignature(string payloadBody, string? signatureHeader)
    {
        if (UseSandboxSimulator && string.IsNullOrWhiteSpace(signatureHeader))
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(signatureHeader))
        {
            return false;
        }

        var keyBytes = Encoding.UTF8.GetBytes(WebhookSecret);
        var bodyBytes = Encoding.UTF8.GetBytes(payloadBody);
        using var hmac = new HMACSHA1(keyBytes);
        var hash = hmac.ComputeHash(bodyBytes);
        var expected = "sha1=" + Convert.ToHexStringLower(hash);

        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(expected),
            Encoding.UTF8.GetBytes(signatureHeader.Trim().ToLowerInvariant()));
    }

    private static string ComputeMd5(string input)
    {
        var bytes = MD5.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexStringLower(bytes);
    }
}
