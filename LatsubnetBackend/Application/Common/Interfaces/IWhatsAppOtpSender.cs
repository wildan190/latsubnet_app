namespace LatsubnetBackend.Application.Common.Interfaces;

public interface IWhatsAppOtpSender
{
    Task SendOtpAsync(
        string internationalPhoneNumber,
        string otp,
        CancellationToken cancellationToken = default);
}
