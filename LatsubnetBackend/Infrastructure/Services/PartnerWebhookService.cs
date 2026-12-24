using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LatsubnetBackend.Application.Common.Interfaces;

namespace LatsubnetBackend.Infrastructure.Services;

/// <summary>
/// Mengirim webhook callback status order ke URL partner. Tidak pernah melempar exception
/// ke pemanggil: kegagalan callback hanya dicatat ke log agar tidak mengganggu alur order.
/// </summary>
public class PartnerWebhookService(HttpClient httpClient, ILogger<PartnerWebhookService> logger)
    : IPartnerWebhookService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public async Task DispatchOrderStatusAsync(
        PartnerWebhookPayload payload,
        string callbackUrl,
        string? callbackSecret,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(callbackUrl))
        {
            return;
        }

        try
        {
            var json = JsonSerializer.Serialize(payload, JsonOptions);

            using var request = new HttpRequestMessage(HttpMethod.Post, callbackUrl)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };
            request.Headers.TryAddWithoutValidation("X-Callback-Event", payload.Event);
            request.Headers.TryAddWithoutValidation("X-Callback-OrderCode", payload.OrderCode);

            if (!string.IsNullOrWhiteSpace(callbackSecret))
            {
                var signature = Convert.ToHexStringLower(
                    HMACSHA256.HashData(
                        Encoding.UTF8.GetBytes(callbackSecret),
                        Encoding.UTF8.GetBytes(json)));
                request.Headers.TryAddWithoutValidation("X-Callback-Signature", $"sha256={signature}");
            }

            using var response = await httpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning(
                    "Webhook partner {OrderCode} ke {Url} direspons {StatusCode}",
                    payload.OrderCode, callbackUrl, (int)response.StatusCode);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Gagal mengirim webhook partner untuk order {OrderCode}", payload.OrderCode);
        }
    }
}
