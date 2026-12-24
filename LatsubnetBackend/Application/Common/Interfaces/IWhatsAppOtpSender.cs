namespace LatsubnetBackend.Application.Common.Interfaces;

public interface IWhatsAppOtpSender
{
    Task SendOtpAsync(
        string mobileNumber,
        string otp,
        CancellationToken cancellationToken = default);
}
