namespace LatsubnetBackend.Application.Common.Exceptions;

public sealed class OtpProviderQuotaExceededException(string message) : Exception(message)
{
}
