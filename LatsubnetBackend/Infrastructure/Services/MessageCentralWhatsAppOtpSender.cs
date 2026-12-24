using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LatsubnetBackend.Application.Common.Exceptions;
using LatsubnetBackend.Application.Common.Interfaces;
using LatsubnetBackend.Domain.ValueObjects;
using Microsoft.AspNetCore.WebUtilities;

namespace LatsubnetBackend.Infrastructure.Services;

public class MessageCentralWhatsAppOtpSender(
    HttpClient httpClient,
    IConfiguration configuration,
    ILogger<MessageCentralWhatsAppOtpSender> logger) : IWhatsAppOtpSender
{
    private static readonly Uri BaseUri = new("https://cpaas.messagecentral.com");

    public async Task SendOtpAsync(
        string mobileNumber,
        string otp,
        CancellationToken cancellationToken = default)
    {
        var authToken = configuration["MessageCentral:AuthToken"];
        var senderIdInput = configuration["MessageCentral:SenderId"];
        var templateName = configuration["MessageCentral:OtpTemplateName"];
        var templateLanguage = configuration["MessageCentral:OtpTemplateLanguage"];

        if (string.IsNullOrWhiteSpace(authToken) ||
            !IndonesiaPhoneNumber.TryNormalize(senderIdInput, out var normalizedSenderId, out _) ||
            string.IsNullOrWhiteSpace(templateName) ||
            string.IsNullOrWhiteSpace(templateLanguage))
        {
            throw new ExternalServiceException("Konfigurasi OTP WhatsApp belum lengkap.");
        }

        var relativeUrl = QueryHelpers.AddQueryString(
            "/verification/v3/send",
            new Dictionary<string, string?>
            {
                ["flowType"] = "WHATSAPP",
                ["messageType"] = "OTP",
                ["type"] = "BROADCAST",
                ["templateName"] = templateName,
                ["senderId"] = normalizedSenderId,
                ["countryCode"] = "62",
                ["mobileNumber"] = mobileNumber,
                ["langId"] = templateLanguage,
                ["variables"] = otp
            });

        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(BaseUri, relativeUrl));
        request.Headers.TryAddWithoutValidation("authToken", authToken);
        HttpResponseMessage response;
        try
        {
            response = await httpClient.SendAsync(request, cancellationToken);
        }
        catch (HttpRequestException exception)
        {
            logger.LogWarning(exception, "Message Central WhatsApp endpoint is unavailable.");
            throw new ExternalServiceException("Layanan OTP WhatsApp sedang tidak tersedia.");
        }

        using (response)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                if (IsQuotaExhausted(body, response.StatusCode))
                {
                    logger.LogWarning("Message Central WhatsApp quota is exhausted.");
                    throw new OtpProviderQuotaExceededException(
                        "Kuota Message Central untuk OTP WhatsApp habis.");
                }

                logger.LogWarning(
                    "Message Central WhatsApp request failed with HTTP {StatusCode}.",
                    (int)response.StatusCode);
                throw new ExternalServiceException("Pengiriman OTP WhatsApp gagal. Coba lagi nanti.");
            }

            int responseCode;
            try
            {
                using var document = JsonDocument.Parse(body);
                responseCode = ReadResponseCode(document.RootElement);
            }
            catch (JsonException exception)
            {
                logger.LogWarning(exception, "Message Central returned an invalid WhatsApp response.");
                throw new ExternalServiceException("Layanan OTP WhatsApp mengembalikan respons tidak valid.");
            }

            if (IsQuotaExhausted(body, response.StatusCode))
            {
                logger.LogWarning("Message Central WhatsApp quota is exhausted.");
                throw new OtpProviderQuotaExceededException(
                    "Kuota Message Central untuk OTP WhatsApp habis.");
            }

            if (responseCode != 200)
            {
                logger.LogWarning(
                    "Message Central WhatsApp request was rejected with provider code {ResponseCode}.",
                    responseCode);
                throw new ExternalServiceException("Pengiriman OTP WhatsApp gagal. Coba lagi nanti.");
            }
        }
    }

    private static int ReadResponseCode(JsonElement root)
    {
        if (!root.TryGetProperty("responseCode", out var codeElement))
        {
            return 0;
        }

        return codeElement.ValueKind switch
        {
            JsonValueKind.String when int.TryParse(codeElement.GetString(), out var code) => code,
            JsonValueKind.Number when codeElement.TryGetInt32(out var code) => code,
            _ => 0
        };
    }

    private static bool IsQuotaExhausted(string body, System.Net.HttpStatusCode statusCode)
    {
        if (statusCode == System.Net.HttpStatusCode.PaymentRequired)
        {
            return true;
        }

        var responseText = body;
        try
        {
            using var document = JsonDocument.Parse(body);
            responseText = GetStringValues(document.RootElement);
        }
        catch (JsonException)
        {
            // Some provider errors are returned as plain text.
        }

        return responseText.Contains("quota exceeded", StringComparison.OrdinalIgnoreCase) ||
               responseText.Contains("quota exhausted", StringComparison.OrdinalIgnoreCase) ||
               responseText.Contains("insufficient balance", StringComparison.OrdinalIgnoreCase) ||
               responseText.Contains("insufficient credit", StringComparison.OrdinalIgnoreCase) ||
               responseText.Contains("out of credit", StringComparison.OrdinalIgnoreCase) ||
               responseText.Contains("credit balance exhausted", StringComparison.OrdinalIgnoreCase) ||
               responseText.Contains("balance exhausted", StringComparison.OrdinalIgnoreCase);
    }

    private static string GetStringValues(JsonElement element)
    {
        return element.ValueKind switch
        {
            JsonValueKind.String => element.GetString() ?? string.Empty,
            JsonValueKind.Object => string.Join(
                ' ',
                element.EnumerateObject().Select(property => GetStringValues(property.Value))),
            JsonValueKind.Array => string.Join(
                ' ',
                element.EnumerateArray().Select(GetStringValues)),
            _ => string.Empty
        };
    }
}
