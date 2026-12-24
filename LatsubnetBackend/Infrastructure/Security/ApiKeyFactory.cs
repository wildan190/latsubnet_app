using System.Security.Cryptography;

namespace LatsubnetBackend.Infrastructure.Security;

/// <summary>
/// Pembuat API Key Open API (format <c>lsub_live_...</c>). Menyimpan hanya hash SHA-256
/// di database; key mentah ditampilkan sekali ke operator.
/// </summary>
public static class ApiKeyFactory
{
    public const int MaxActiveKeysPerUser = 10;

    public static (string RawKey, string Prefix, string Hash) Generate()
    {
        var rawKey = $"lsub_live_{Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(20))}";
        var prefix = rawKey[..16];
        var hash = ApiKeyAuthenticationHandler.ComputeSha256Hex(rawKey);
        return (rawKey, prefix, hash);
    }
}
