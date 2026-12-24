using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LatsubnetBackend.Application.Common.Interfaces;

namespace LatsubnetBackend.Infrastructure.Services;

public class MidtransService(
    HttpClient httpClient,
    IConfiguration configuration,
    ILogger<MidtransService> logger) : IMidtransService
{
    private string ServerKey => configuration["Midtrans:ServerKey"] ?? "SB-Mid-server-demo";
    private bool IsProduction => bool.TryParse(configuration["Midtrans:IsProduction"], out var prod) && prod;
    private bool UseSandboxSimulator => bool.TryParse(configuration["Midtrans:UseSandboxSimulator"], out var sim) && sim;

    public async Task<MidtransSnapResult> CreateSnapTransactionAsync(
        string orderCode,
        decimal amount,
        string productName,
        string? customerEmail,
        string? customerPhone,
        string paymentMethod,
        string notificationUrl,
        CancellationToken cancellationToken = default)
    {
        if (UseSandboxSimulator)
        {
            var simToken = $"SIM-SNAP-{Guid.NewGuid():N}"[..24];
            var frontendUrl = (configuration["App:FrontendUrl"] ?? "http://localhost:3000").TrimEnd('/');
            var simRedirect = $"{frontendUrl}/orders/{orderCode}?sim_pay=1";
            var simRaw = JsonSerializer.Serialize(new
            {
                token = simToken,
                redirect_url = simRedirect,
                notification_url = notificationUrl,
                payment_method = paymentMethod,
                gross_amount = amount
            });

            return new MidtransSnapResult(
                true,
                simToken,
                simRedirect,
                "Sandbox Simulator: Snap token berhasil dibuat.",
                simRaw);
        }

        try
        {
            var snapBase = IsProduction
                ? "https://app.midtrans.com/snap/v1/transactions"
                : "https://app.sandbox.midtrans.com/snap/v1/transactions";

            var authBytes = Encoding.UTF8.GetBytes($"{ServerKey}:");
            var request = new HttpRequestMessage(HttpMethod.Post, snapBase);
            request.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(authBytes));
            if (!string.IsNullOrWhiteSpace(notificationUrl))
            {
                request.Headers.Add("X-Override-Notification", notificationUrl);
            }

            var rawFrontend = configuration["App:FrontendUrl"] ?? "https://app.latsubnet.com";
            var primaryFrontendUrl = rawFrontend
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .FirstOrDefault()?.TrimEnd('/') ?? "https://app.latsubnet.com";

            var customerDetails = new Dictionary<string, string>();
            if (!string.IsNullOrWhiteSpace(customerEmail))
            {
                customerDetails["email"] = customerEmail;
            }
            if (!string.IsNullOrWhiteSpace(customerPhone))
            {
                customerDetails["phone"] = customerPhone;
            }

            var payload = new
            {
                transaction_details = new
                {
                    order_id = orderCode,
                    gross_amount = (long)Math.Round(amount)
                },
                customer_details = customerDetails,
                item_details = new[]
                {
                    new
                    {
                        id = orderCode,
                        price = (long)Math.Round(amount),
                        quantity = 1,
                        name = productName.Length > 50 ? productName[..50] : productName
                    }
                },
                callbacks = new
                {
                    finish = primaryFrontendUrl,
                    unfinish = primaryFrontendUrl,
                    error = primaryFrontendUrl
                }
            };

            request.Content = JsonContent.Create(payload);
            var response = await httpClient.SendAsync(request, cancellationToken);
            var raw = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                return new MidtransSnapResult(false, null, null, $"Midtrans error: {raw}", raw);
            }

            using var doc = JsonDocument.Parse(raw);
            var token = doc.RootElement.TryGetProperty("token", out var t) ? t.GetString() : null;
            var redirectUrl = doc.RootElement.TryGetProperty("redirect_url", out var r) ? r.GetString() : null;

            return new MidtransSnapResult(true, token, redirectUrl, "Midtrans Snap token created.", raw);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error creating Midtrans Snap transaction for {OrderCode}", orderCode);
            return new MidtransSnapResult(false, null, null, ex.Message);
        }
    }

    public async Task<MidtransRefundResult> RefundTransactionAsync(
        string orderCode,
        decimal amount,
        string reason,
        CancellationToken cancellationToken = default)
    {
        var refundKey = $"REF-{orderCode}-{DateTime.UtcNow:yyyyMMddHHmmss}";

        if (UseSandboxSimulator)
        {
            var simRaw = JsonSerializer.Serialize(new
            {
                status_code = "200",
                status_message = "Success, refund request is approved",
                order_id = orderCode,
                refund_key = refundKey,
                refund_amount = (long)Math.Round(amount),
                reason
            });

            return new MidtransRefundResult(
                true,
                refundKey,
                "Sandbox Simulator: Dana berhasil di-refund otomatis ke pelanggan.",
                simRaw);
        }

        try
        {
            var apiBase = IsProduction
                ? $"https://api.midtrans.com/v2/{orderCode}/refund"
                : $"https://api.sandbox.midtrans.com/v2/{orderCode}/refund";

            var authBytes = Encoding.UTF8.GetBytes($"{ServerKey}:");
            var request = new HttpRequestMessage(HttpMethod.Post, apiBase);
            request.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(authBytes));
            request.Content = JsonContent.Create(new
            {
                refund_key = refundKey,
                amount = (long)Math.Round(amount),
                reason
            });

            var response = await httpClient.SendAsync(request, cancellationToken);
            var raw = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                return new MidtransRefundResult(
                    false,
                    refundKey,
                    $"Auto-refund Midtrans tidak tersedia untuk kanal ini ({(int)response.StatusCode}): {raw}",
                    raw);
            }

            using var doc = JsonDocument.Parse(raw);
            var statusCode = doc.RootElement.TryGetProperty("status_code", out var sc) ? sc.GetString() : null;
            var statusMsg = doc.RootElement.TryGetProperty("status_message", out var sm) ? sm.GetString() : null;
            var ok = statusCode is "200" or "201";

            return new MidtransRefundResult(
                ok,
                refundKey,
                statusMsg ?? (ok ? "Dana berhasil di-refund via Midtrans." : $"Refund ditolak: {raw}"),
                raw);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error refunding Midtrans transaction for {OrderCode}", orderCode);
            return new MidtransRefundResult(false, refundKey, ex.Message);
        }
    }

    public bool VerifyNotificationSignature(string orderId, string statusCode, string grossAmount, string signatureKey)
    {
        if (UseSandboxSimulator && signatureKey == "SIMULATOR")
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(signatureKey))
        {
            return false;
        }

        var raw = $"{orderId}{statusCode}{grossAmount}{ServerKey}";
        var hash = SHA512.HashData(Encoding.UTF8.GetBytes(raw));
        var expected = Convert.ToHexStringLower(hash);

        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(expected),
            Encoding.UTF8.GetBytes(signatureKey.Trim().ToLowerInvariant()));
    }
}
