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
        string customerEmail,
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

            var payload = new
            {
                transaction_details = new
                {
                    order_id = orderCode,
                    gross_amount = (long)Math.Round(amount)
                },
                customer_details = new
                {
                    email = customerEmail,
                    phone = customerPhone ?? ""
                },
                item_details = new[]
                {
                    new
                    {
                        id = orderCode,
                        price = (long)Math.Round(amount),
                        quantity = 1,
                        name = productName.Length > 50 ? productName[..50] : productName
                    }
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
