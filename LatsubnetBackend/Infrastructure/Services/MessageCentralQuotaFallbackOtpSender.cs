using LatsubnetBackend.Application.Common.Exceptions;
using LatsubnetBackend.Application.Common.Interfaces;

namespace LatsubnetBackend.Infrastructure.Services;

public class MessageCentralQuotaFallbackOtpSender(
    MessageCentralWhatsAppOtpSender primarySender,
    FazzpassWhatsAppOtpSender fallbackSender,
    ILogger<MessageCentralQuotaFallbackOtpSender> logger) : IWhatsAppOtpSender
{
    public async Task SendOtpAsync(
        string mobileNumber,
        string otp,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await primarySender.SendOtpAsync(mobileNumber, otp, cancellationToken);
        }
        catch (OtpProviderQuotaExceededException)
        {
            logger.LogWarning(
                "Falling back to FazzPass after Message Central WhatsApp quota exhaustion.");
            await fallbackSender.SendOtpAsync(mobileNumber, otp, cancellationToken);
        }
    }
}
