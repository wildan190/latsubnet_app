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
    private string Username => (configuration["Digiflazz:Username"] ?? "demo-username").Trim();
    private string ApiKey => (configuration["Digiflazz:ApiKey"] ?? "demo-api-key").Trim();
    private string WebhookSecret => (configuration["Digiflazz:WebhookSecret"] ?? "demo-webhook-secret").Trim();
    private string BaseUrl => (configuration["Digiflazz:BaseUrl"] ?? "https://api.digiflazz.com/v1").TrimEnd('/');
    private bool UseSandboxSimulator => bool.TryParse(configuration["Digiflazz:UseSandboxSimulator"], out var sim) && sim;
    private bool UseTestingMode => bool.TryParse(configuration["Digiflazz:UseTestingMode"], out var tst) && tst;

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
            if (doc.RootElement.TryGetProperty("data", out var data))
            {
                var rc = ReadStringOrNull(data, "rc");
                var msg = ReadStringOrNull(data, "message");
                if (!string.IsNullOrEmpty(rc) && rc != "00")
                {
                    return new DigiflazzBalanceResult(false, 0, $"Digiflazz ({rc}): {msg ?? raw}", raw);
                }

                if (data.TryGetProperty("deposit", out var depositEl))
                {
                    var balance = ReadDecimal(depositEl);
                    return new DigiflazzBalanceResult(true, balance, "Saldo berhasil diambil dari Digiflazz.", raw);
                }
            }

            return new DigiflazzBalanceResult(false, 0, $"Gagal cek saldo Digiflazz: {raw}", raw);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error checking Digiflazz balance");
            return new DigiflazzBalanceResult(false, 0, ex.Message);
        }
    }

    public async Task<List<DigiflazzPriceItem>> GetPriceListAsync(string cmd = "prepaid", CancellationToken cancellationToken = default)
    {
        var normalizedCmd = string.Equals(cmd, "pasca", StringComparison.OrdinalIgnoreCase) ? "pasca" : "prepaid";

        if (UseSandboxSimulator)
        {
            if (normalizedCmd == "pasca")
            {
                return
                [
                    new("pln", "PLN Pascabayar", "Pascabayar", "PLN", "Pascabayar", 2500, true, true, true, 0, true, "Tagihan Listrik PLN Pascabayar", "Digiflazz Sim", null, null, 2500, 1800),
                    new("pdam", "PDAM Tirta", "Pascabayar", "PDAM", "Pascabayar", 2500, true, true, true, 0, true, "Tagihan Air PDAM", "Digiflazz Sim", null, null, 2500, 550),
                    new("internet", "Internet / IndiHome", "Pascabayar", "INTERNET", "Pascabayar", 2500, true, true, true, 0, true, "Tagihan Internet Pascabayar", "Digiflazz Sim", null, null, 2500, 1000),
                    new("bpjs", "BPJS Kesehatan", "Pascabayar", "BPJS KESEHATAN", "Pascabayar", 2500, true, true, true, 0, true, "Tagihan BPJS Kesehatan", "Digiflazz Sim", null, null, 2500, 800)
                ];
            }

            return
            [
                new("xld10", "XL Paket Data / Pulsa 10.000 (Test Case)", "Pulsa", "XL", "Umum", 10000, true, true, true, 0, true, "Test case prepaid Digiflazz: 087800001230 (Sukses), 1232 (Gagal), 1233 (Pending)"),
                new("ML86", "Mobile Legends 86 Diamonds", "Games", "MOBILE LEGENDS", "Umum", 19500, true, true, true, 0, true, "Sandbox Digiflazz ML86"),
                new("ML172", "Mobile Legends 172 Diamonds", "Games", "MOBILE LEGENDS", "Umum", 38900, true, true, true, 0, true, "Sandbox Digiflazz ML172"),
                new("FF70", "Free Fire 70 Diamonds", "Games", "FREE FIRE", "Umum", 9200, true, true, true, 0, true, "Sandbox Digiflazz FF70"),
                new("TSEL10", "Pulsa Telkomsel 10.000", "Pulsa", "TELKOMSEL", "Umum", 10150, true, true, true, 0, true, "Sandbox Digiflazz TSEL10"),
                new("PLN20", "Token PLN 20.000", "PLN", "PLN", "Umum", 20100, true, true, true, 0, true, "Sandbox Digiflazz PLN20")
            ];
        }

        var sign = ComputeMd5($"{Username}{ApiKey}pricelist");
        var payload = new { cmd = normalizedCmd, username = Username, sign };
        var response = await httpClient.PostAsJsonAsync($"{BaseUrl}/price-list", payload, cancellationToken);
        var raw = await response.Content.ReadAsStringAsync(cancellationToken);

        using var doc = JsonDocument.Parse(raw);
        var items = new List<DigiflazzPriceItem>();

        if (doc.RootElement.TryGetProperty("data", out var data))
        {
            if (data.ValueKind == JsonValueKind.Object)
            {
                var rc = ReadString(data, "rc", ((int)response.StatusCode).ToString());
                var msg = ReadString(data, "message", raw);
                throw new InvalidOperationException($"Digiflazz price-list gagal (rc: {rc}): {msg}");
            }

            if (data.ValueKind == JsonValueKind.Array)
            {
            foreach (var el in data.EnumerateArray())
            {
                var sku = ReadString(el, "buyer_sku_code");
                var name = ReadString(el, "product_name");
                var category = ReadString(el, "category");
                var brand = ReadString(el, "brand");
                var sellerName = ReadStringOrNull(el, "seller_name");
                var buyerStatus = ReadBool(el, "buyer_product_status");
                var sellerStatus = ReadBool(el, "seller_product_status");
                var desc = ReadStringOrNull(el, "desc");

                if (normalizedCmd == "pasca")
                {
                    var admin = el.TryGetProperty("admin", out var admEl) ? ReadDecimal(admEl) : 0m;
                    var commission = el.TryGetProperty("commission", out var comEl) ? ReadDecimal(comEl) : 0m;
                    items.Add(new DigiflazzPriceItem(
                        sku,
                        name,
                        string.IsNullOrWhiteSpace(category) ? "Pascabayar" : category,
                        brand,
                        "Pascabayar",
                        admin,
                        buyerStatus,
                        sellerStatus,
                        true,
                        0,
                        true,
                        desc,
                        sellerName,
                        null,
                        null,
                        admin,
                        commission));
                }
                else
                {
                    var price = el.TryGetProperty("price", out var prEl) ? ReadDecimal(prEl) : 0m;
                    var type = ReadString(el, "type", "Umum");
                    var unlimited = ReadBool(el, "unlimited_stock");
                    var stock = el.TryGetProperty("stock", out var stEl) ? ReadInt(stEl) : 0;
                    var multi = ReadBool(el, "multi");
                    var startCut = ReadStringOrNull(el, "start_cut_off");
                    var endCut = ReadStringOrNull(el, "end_cut_off");

                    items.Add(new DigiflazzPriceItem(
                        sku,
                        name,
                        category,
                        brand,
                        type,
                        price,
                        buyerStatus,
                        sellerStatus,
                        unlimited,
                        stock,
                        multi,
                        desc,
                        sellerName,
                        startCut,
                        endCut));
                }
            }
            }
        }

        return items;
    }

    public async Task<DigiflazzOrderResult> CreateTransactionAsync(
        string buyerSkuCode,
        string customerNo,
        string refId,
        decimal? maxPrice = null,
        string? cbUrl = null,
        CancellationToken cancellationToken = default)
    {
        if (UseSandboxSimulator)
        {
            return SimulatePrepaidTransaction(buyerSkuCode, customerNo, refId);
        }

        try
        {
            var sign = ComputeMd5($"{Username}{ApiKey}{refId}");
            var payload = new Dictionary<string, object?>
            {
                ["username"] = Username,
                ["buyer_sku_code"] = buyerSkuCode,
                ["customer_no"] = customerNo,
                ["ref_id"] = refId,
                ["sign"] = sign
            };
            if (UseTestingMode) payload["testing"] = true;
            if (maxPrice.HasValue) payload["max_price"] = (long)Math.Round(maxPrice.Value);
            if (!string.IsNullOrWhiteSpace(cbUrl)) payload["cb_url"] = cbUrl;

            return await SendTransactionRequestAsync(payload, refId, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error creating Digiflazz transaction for RefId {RefId}", refId);
            return new DigiflazzOrderResult(false, "Gagal", null, ex.Message);
        }
    }

    public async Task<DigiflazzPostpaidInquiryResult> InquirePostpaidAsync(
        string buyerSkuCode,
        string customerNo,
        string refId,
        CancellationToken cancellationToken = default)
    {
        if (UseSandboxSimulator)
        {
            return SimulatePostpaidInquiry(buyerSkuCode, customerNo, refId);
        }

        try
        {
            var sign = ComputeMd5($"{Username}{ApiKey}{refId}");
            var payload = new Dictionary<string, object?>
            {
                ["commands"] = "inq-pasca",
                ["username"] = Username,
                ["buyer_sku_code"] = buyerSkuCode,
                ["customer_no"] = customerNo,
                ["ref_id"] = refId,
                ["sign"] = sign
            };
            if (UseTestingMode) payload["testing"] = true;

            var response = await httpClient.PostAsJsonAsync($"{BaseUrl}/transaction", payload, cancellationToken);
            var raw = await response.Content.ReadAsStringAsync(cancellationToken);

            using var doc = JsonDocument.Parse(raw);
            if (doc.RootElement.TryGetProperty("data", out var data))
            {
                var status = ReadString(data, "status", "Gagal");
                var rc = ReadString(data, "rc", "99");
                var message = ReadString(data, "message");
                var ok = string.Equals(status, "Sukses", StringComparison.OrdinalIgnoreCase);

                JsonElement? descClone = null;
                if (data.TryGetProperty("desc", out var descEl))
                {
                    descClone = descEl.Clone();
                }

                return new DigiflazzPostpaidInquiryResult(
                    ok,
                    ReadString(data, "ref_id", refId),
                    ReadString(data, "customer_no", customerNo),
                    ReadStringOrNull(data, "customer_name"),
                    ReadString(data, "buyer_sku_code", buyerSkuCode),
                    data.TryGetProperty("admin", out var admEl) ? ReadDecimal(admEl) : 0m,
                    data.TryGetProperty("price", out var prEl) ? ReadDecimal(prEl) : 0m,
                    data.TryGetProperty("selling_price", out var spEl) ? ReadDecimal(spEl) : 0m,
                    status,
                    rc,
                    message,
                    ReadStringOrNull(data, "periode"),
                    descClone,
                    raw);
            }

            return new DigiflazzPostpaidInquiryResult(false, refId, customerNo, null, buyerSkuCode, 0, 0, 0, "Gagal", "99", $"Respons Digiflazz tidak valid: {raw}", null, null, raw);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error inquiring postpaid for RefId {RefId}", refId);
            return new DigiflazzPostpaidInquiryResult(false, refId, customerNo, null, buyerSkuCode, 0, 0, 0, "Gagal", "99", ex.Message);
        }
    }

    public async Task<DigiflazzOrderResult> PayPostpaidAsync(
        string buyerSkuCode,
        string customerNo,
        string refId,
        CancellationToken cancellationToken = default)
    {
        if (UseSandboxSimulator)
        {
            return SimulatePostpaidPayment(buyerSkuCode, customerNo, refId);
        }

        try
        {
            var sign = ComputeMd5($"{Username}{ApiKey}{refId}");
            var payload = new Dictionary<string, object?>
            {
                ["commands"] = "pay-pasca",
                ["username"] = Username,
                ["buyer_sku_code"] = buyerSkuCode,
                ["customer_no"] = customerNo,
                ["ref_id"] = refId,
                ["sign"] = sign
            };
            if (UseTestingMode) payload["testing"] = true;

            return await SendTransactionRequestAsync(payload, refId, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error paying postpaid for RefId {RefId}", refId);
            return new DigiflazzOrderResult(false, "Gagal", null, ex.Message);
        }
    }

    public async Task<DigiflazzOrderResult> CheckTransactionStatusAsync(
        string buyerSkuCode,
        string customerNo,
        string refId,
        bool isPostpaid = false,
        CancellationToken cancellationToken = default)
    {
        if (UseSandboxSimulator)
        {
            var simulatedSn = $"SN-CHK-{DateTime.UtcNow:yyyyMMddHHmmss}-{Random.Shared.Next(1000, 9999)}";
            return new DigiflazzOrderResult(
                true,
                "Sukses",
                simulatedSn,
                "Cek Status Simulator: Transaksi Sukses.",
                "00",
                null,
                5_000_000m,
                JsonSerializer.Serialize(new { data = new { ref_id = refId, customer_no = customerNo, buyer_sku_code = buyerSkuCode, status = "Sukses", rc = "00", sn = simulatedSn } }));
        }

        try
        {
            var sign = ComputeMd5($"{Username}{ApiKey}{refId}");
            var payload = new Dictionary<string, object?>
            {
                ["username"] = Username,
                ["buyer_sku_code"] = buyerSkuCode,
                ["customer_no"] = customerNo,
                ["ref_id"] = refId,
                ["sign"] = sign
            };
            if (isPostpaid)
            {
                payload["commands"] = "status-pasca";
            }

            return await SendTransactionRequestAsync(payload, refId, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error checking status for RefId {RefId}", refId);
            return new DigiflazzOrderResult(false, "Gagal", null, ex.Message);
        }
    }

    public async Task<DigiflazzPlnInquiryResult> InquiryPlnAsync(string customerNo, CancellationToken cancellationToken = default)
    {
        if (UseSandboxSimulator)
        {
            var isFail = customerNo.EndsWith("0003");
            if (isFail)
            {
                return new DigiflazzPlnInquiryResult(false, "Gagal", "02", "ID Pelanggan PLN tidak ditemukan (Simulator)", customerNo);
            }

            return new DigiflazzPlnInquiryResult(
                true,
                "Sukses",
                "00",
                "Transaksi Sukses",
                customerNo,
                customerNo,
                "523300817840",
                "DAVID (SIMULATOR)",
                "R1 /000001300",
                JsonSerializer.Serialize(new
                {
                    data = new
                    {
                        message = "Transaksi Sukses",
                        status = "Sukses",
                        rc = "00",
                        customer_no = customerNo,
                        meter_no = customerNo,
                        subscriber_id = "523300817840",
                        name = "DAVID (SIMULATOR)",
                        segment_power = "R1 /000001300"
                    }
                }));
        }

        try
        {
            var sign = ComputeMd5($"{Username}{ApiKey}{customerNo}");
            var payload = new
            {
                username = Username,
                customer_no = customerNo,
                sign
            };

            var response = await httpClient.PostAsJsonAsync($"{BaseUrl}/inquiry-pln", payload, cancellationToken);
            var raw = await response.Content.ReadAsStringAsync(cancellationToken);

            using var doc = JsonDocument.Parse(raw);
            if (doc.RootElement.TryGetProperty("data", out var data))
            {
                var status = ReadString(data, "status", "Gagal");
                var rc = ReadString(data, "rc", "99");
                var message = ReadString(data, "message");
                var ok = string.Equals(status, "Sukses", StringComparison.OrdinalIgnoreCase);

                return new DigiflazzPlnInquiryResult(
                    ok,
                    status,
                    rc,
                    message,
                    ReadString(data, "customer_no", customerNo),
                    ReadStringOrNull(data, "meter_no"),
                    ReadStringOrNull(data, "subscriber_id"),
                    ReadStringOrNull(data, "name"),
                    ReadStringOrNull(data, "segment_power"),
                    raw);
            }

            return new DigiflazzPlnInquiryResult(false, "Gagal", "99", $"Respons Digiflazz tidak valid: {raw}", customerNo, RawJson: raw);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error Inquiry PLN for {CustomerNo}", customerNo);
            return new DigiflazzPlnInquiryResult(false, "Gagal", "99", ex.Message, customerNo);
        }
    }

    public async Task<DigiflazzDepositResult> RequestDepositAsync(
        decimal amount,
        string bank,
        string ownerName,
        CancellationToken cancellationToken = default)
    {
        if (UseSandboxSimulator)
        {
            var uniqueAmount = amount + 123;
            var notes = "SIM88XY";
            var simRaw = JsonSerializer.Serialize(new
            {
                data = new
                {
                    rc = "00",
                    bank = bank.ToUpperInvariant(),
                    payment_method = "Bank Transfer",
                    account_no = "0123 4567 89",
                    notes,
                    amount = uniqueAmount
                }
            });

            return new DigiflazzDepositResult(
                true,
                "00",
                bank.ToUpperInvariant(),
                "Bank Transfer",
                "0123 4567 89",
                notes,
                uniqueAmount,
                "Tiket deposit Simulator berhasil dibuat.",
                simRaw);
        }

        try
        {
            var sign = ComputeMd5($"{Username}{ApiKey}deposit");
            var payload = new
            {
                username = Username,
                amount = (long)Math.Round(amount),
                Bank = bank.Trim().ToUpperInvariant(),
                owner_name = ownerName.Trim(),
                sign
            };

            var response = await httpClient.PostAsJsonAsync($"{BaseUrl}/deposit", payload, cancellationToken);
            var raw = await response.Content.ReadAsStringAsync(cancellationToken);

            using var doc = JsonDocument.Parse(raw);
            if (doc.RootElement.TryGetProperty("data", out var data))
            {
                var rc = ReadString(data, "rc", "99");
                var ok = rc == "00";
                return new DigiflazzDepositResult(
                    ok,
                    rc,
                    ReadString(data, "bank", bank),
                    ReadString(data, "payment_method", "Bank Transfer"),
                    ReadString(data, "account_no"),
                    ReadString(data, "notes"),
                    data.TryGetProperty("amount", out var amtEl) ? ReadDecimal(amtEl) : amount,
                    ok ? "Tiket deposit berhasil dibuat." : $"Deposit gagal (rc: {rc})",
                    raw);
            }

            return new DigiflazzDepositResult(false, "99", bank, "", "", "", amount, $"Respons Digiflazz tidak valid: {raw}", raw);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error requesting Digiflazz deposit");
            return new DigiflazzDepositResult(false, "99", bank, "", "", "", amount, ex.Message);
        }
    }

    public bool VerifyWebhookSignature(string payloadBody, string? signatureHeader)
    {
        if (UseSandboxSimulator && signatureHeader == "SIMULATOR")
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(signatureHeader))
        {
            return false;
        }

        var keyBytes = Encoding.UTF8.GetBytes(WebhookSecret);
        var payloadBytes = Encoding.UTF8.GetBytes(payloadBody);
        var hash = HMACSHA1.HashData(keyBytes, payloadBytes);
        var expected = $"sha1={Convert.ToHexString(hash).ToLowerInvariant()}";

        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(expected),
            Encoding.UTF8.GetBytes(signatureHeader.Trim().ToLowerInvariant()));
    }

    private async Task<DigiflazzOrderResult> SendTransactionRequestAsync(
        Dictionary<string, object?> payload,
        string refId,
        CancellationToken cancellationToken)
    {
        var response = await httpClient.PostAsJsonAsync($"{BaseUrl}/transaction", payload, cancellationToken);
        var raw = await response.Content.ReadAsStringAsync(cancellationToken);

        using var doc = JsonDocument.Parse(raw);
        if (doc.RootElement.TryGetProperty("data", out var data))
        {
            var rc = ReadStringOrNull(data, "rc");
            var rawStatus = ReadString(data, "status", "");
            var status = string.IsNullOrWhiteSpace(rawStatus)
                ? (!string.IsNullOrEmpty(rc) && rc != "00" && rc != "03" ? "Gagal" : "Pending")
                : rawStatus;
            var message = ReadString(data, "message");
            var sn = ReadStringOrNull(data, "sn");
            decimal? price = data.TryGetProperty("price", out var prEl) ? ReadDecimal(prEl) : null;
            decimal? saldo = data.TryGetProperty("buyer_last_saldo", out var slEl) ? ReadDecimal(slEl) : null;
            var ok = !string.Equals(status, "Gagal", StringComparison.OrdinalIgnoreCase);

            var displayMessage = !ok && !string.IsNullOrWhiteSpace(rc)
                ? $"[RC {rc}] {(string.IsNullOrWhiteSpace(message) ? "Transaksi ditolak Digiflazz" : message)}"
                : message;

            return new DigiflazzOrderResult(ok, status, sn, displayMessage, rc, price, saldo, raw);
        }

        return new DigiflazzOrderResult(false, "Gagal", null, $"Respons Digiflazz tidak valid untuk {refId}: {raw}", "99", null, null, raw);
    }

    private static DigiflazzOrderResult SimulatePrepaidTransaction(string buyerSkuCode, string customerNo, string refId)
    {
        // Mengikuti testcase.md Digiflazz Prepaid
        if (customerNo == "087800001230")
        {
            const string sn = "1234567890";
            var raw = JsonSerializer.Serialize(new { data = new { ref_id = refId, customer_no = customerNo, buyer_sku_code = buyerSkuCode, message = "Transaksi Sukses", status = "Sukses", rc = "00", sn, buyer_last_saldo = 990000, price = 10000 } });
            return new DigiflazzOrderResult(true, "Sukses", sn, "Transaksi Sukses", "00", 10000, 990000, raw);
        }
        if (customerNo == "087800001232")
        {
            var raw = JsonSerializer.Serialize(new { data = new { ref_id = refId, customer_no = customerNo, buyer_sku_code = buyerSkuCode, message = "Transaksi Gagal", status = "Gagal", rc = "02", buyer_last_saldo = 1000000, price = 10000 } });
            return new DigiflazzOrderResult(false, "Gagal", null, "Transaksi Gagal", "02", 10000, 1000000, raw);
        }

        var simulatedSn = $"SN-SIM-{DateTime.UtcNow:yyyyMMddHHmmss}-{Random.Shared.Next(1000, 9999)}";
        var simJson = JsonSerializer.Serialize(new
        {
            data = new
            {
                ref_id = refId,
                customer_no = customerNo,
                buyer_sku_code = buyerSkuCode,
                status = "Pending",
                rc = "03",
                message = "Transaksi pending (Sandbox Simulator)",
                sn = simulatedSn
            }
        });
        return new DigiflazzOrderResult(true, "Pending", simulatedSn, "Pesanan diteruskan ke Digiflazz (Simulator).", "03", null, null, simJson);
    }

    private static DigiflazzPostpaidInquiryResult SimulatePostpaidInquiry(string buyerSkuCode, string customerNo, string refId)
    {
        // Mengikuti testcase.md Digiflazz Postpaid Inquiry gagal
        if (customerNo is "530000000003" or "1013227" or "6391601002" or "8801234560002" or "6391601202" or "081234554321")
        {
            return new DigiflazzPostpaidInquiryResult(false, refId, customerNo, null, buyerSkuCode, 0, 0, 0, "Gagal", "02", "Inquiry Gagal (Test Case)");
        }

        var twoBills = customerNo is "530000000002" or "630000000002";
        var admin = twoBills ? 5000m : 2500m;
        var price = twoBills ? 23000m : 10000m;
        var selling = twoBills ? 25000m : 11000m;

        var raw = JsonSerializer.Serialize(new
        {
            data = new
            {
                ref_id = refId,
                customer_no = customerNo,
                customer_name = twoBills ? "Nama Pelanggan Kedua" : "Nama Pelanggan Pertama",
                buyer_sku_code = buyerSkuCode,
                admin,
                message = "Transaksi Sukses",
                status = "Sukses",
                rc = "00",
                periode = "202612",
                buyer_last_saldo = 100000,
                price,
                selling_price = selling,
                desc = new { tarif = "R1", daya = 1300, lembar_tagihan = twoBills ? 2 : 1 }
            }
        });

        using var doc = JsonDocument.Parse(raw);
        var descEl = doc.RootElement.GetProperty("data").GetProperty("desc").Clone();

        return new DigiflazzPostpaidInquiryResult(
            true,
            refId,
            customerNo,
            twoBills ? "Nama Pelanggan Kedua" : "Nama Pelanggan Pertama",
            buyerSkuCode,
            admin,
            price,
            selling,
            "Sukses",
            "00",
            "Transaksi Sukses (Simulator)",
            "202612",
            descEl,
            raw);
    }

    private static DigiflazzOrderResult SimulatePostpaidPayment(string buyerSkuCode, string customerNo, string refId)
    {
        if (customerNo is "530000000006" or "1013230" or "6391601005" or "8801234560005" or "6391601205" or "081234554324")
        {
            return new DigiflazzOrderResult(false, "Gagal", null, "Pembayaran Gagal (Test Case)", "02");
        }

        if (customerNo.StartsWith("63000") || customerNo.StartsWith("20132") || customerNo.StartsWith("73916") || customerNo.StartsWith("98012") || customerNo.StartsWith("081244"))
        {
            return new DigiflazzOrderResult(true, "Pending", null, "Transaksi Pending (menunggu callback)", "03");
        }

        const string sn = "S1234554321N";
        return new DigiflazzOrderResult(true, "Sukses", sn, "Pembayaran Tagihan Sukses (Simulator)", "00", 10000, 90000);
    }

    private static string ComputeMd5(string input)
    {
        var bytes = MD5.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private static string ReadString(JsonElement el, string prop, string fallback = "") =>
        el.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? fallback : fallback;

    private static string? ReadStringOrNull(JsonElement el, string prop) =>
        el.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static bool ReadBool(JsonElement el, string prop) =>
        el.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.True;

    private static decimal ReadDecimal(JsonElement el) =>
        el.ValueKind == JsonValueKind.Number
            ? el.GetDecimal()
            : el.ValueKind == JsonValueKind.String && decimal.TryParse(el.GetString(), out var d) ? d : 0m;

    private static int ReadInt(JsonElement el) =>
        el.ValueKind == JsonValueKind.Number
            ? el.GetInt32()
            : el.ValueKind == JsonValueKind.String && int.TryParse(el.GetString(), out var i) ? i : 0;
}
