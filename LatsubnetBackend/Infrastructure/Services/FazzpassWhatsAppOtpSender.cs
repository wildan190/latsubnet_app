using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LatsubnetBackend.Application.Common.Exceptions;
using LatsubnetBackend.Application.Common.Interfaces;

namespace LatsubnetBackend.Infrastructure.Services;

public class FazzpassWhatsAppOtpSender(
    HttpClient httpClient,
    IConfiguration configuration,
    ILogger<FazzpassWhatsAppOtpSender> logger) : IWhatsAppOtpSender
{
    private static readonly Uri BaseUri = new("https://api.fazpass.com");

    public async Task SendOtpAsync(
        string internationalPhoneNumber,
        string otp,
        CancellationToken cancellationToken = default)
    {
        var merchantKey = configuration["Fazzpass:MerchantKey"];
        var gatewayKey = configuration["Fazzpass:GatewayKey"];
        if (string.IsNullOrWhiteSpace(merchantKey) || string.IsNullOrWhiteSpace(gatewayKey))
        {
            throw new ExternalServiceException("Konfigurasi OTP FazzPass belum lengkap.");
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(BaseUri, "/v1/otp/send"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", merchantKey);
        request.Content = JsonContent.Create(new
        {
            phone = internationalPhoneNumber,
            otp,
            gateway_key = gatewayKey
        });

        HttpResponseMessage response;
        try
        {
            response = await httpClient.SendAsync(request, cancellationToken);
        }
        catch (HttpRequestException exception)
        {
            logger.LogWarning(exception, "FazzPass WhatsApp OTP endpoint is unavailable.");
            throw new ExternalServiceException("Layanan OTP cadangan sedang tidak tersedia.");
        }

        using (response)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning(
                    "FazzPass WhatsApp OTP request failed with HTTP {StatusCode}.",
                    (int)response.StatusCode);
                throw new ExternalServiceException("Pengiriman OTP WhatsApp melalui layanan cadangan gagal.");
            }

            try
            {
                using var document = JsonDocument.Parse(body);
                var root = document.RootElement;
                var isSuccessful = root.TryGetProperty("status", out var status) &&
                                   status.ValueKind == JsonValueKind.True;
                var hasSuccessCode = root.TryGetProperty("code", out var code) &&
                                     code.ValueKind == JsonValueKind.String &&
                                     code.GetString() == "2000200";
                if (!isSuccessful || !hasSuccessCode)
                {
                    logger.LogWarning("FazzPass rejected the WhatsApp OTP request.");
                    throw new ExternalServiceException(
                        "Pengiriman OTP WhatsApp melalui layanan cadangan gagal.");
                }
            }
            catch (JsonException exception)
            {
                logger.LogWarning(exception, "FazzPass returned an invalid WhatsApp OTP response.");
                throw new ExternalServiceException(
                    "Layanan OTP cadangan mengembalikan respons tidak valid.");
            }
        }
    }
}
