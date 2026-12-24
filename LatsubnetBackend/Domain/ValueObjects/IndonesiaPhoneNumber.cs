using System.Text.RegularExpressions;

namespace LatsubnetBackend.Domain.ValueObjects;

public static partial class IndonesiaPhoneNumber
{
    [GeneratedRegex(@"^628\d{7,12}$", RegexOptions.CultureInvariant)]
    private static partial Regex NormalizedPhoneRegex();

    public static bool TryNormalize(string? value, out string normalized, out string mobileNumber)
    {
        normalized = string.Empty;
        mobileNumber = string.Empty;

        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var input = value.Trim();
        if (input.StartsWith('+'))
        {
            input = input[1..];
        }

        if (!input.All(char.IsAsciiDigit))
        {
            return false;
        }

        if (input.StartsWith('0'))
        {
            input = $"62{input[1..]}";
        }

        if (!NormalizedPhoneRegex().IsMatch(input))
        {
            return false;
        }

        normalized = input;
        mobileNumber = input[2..];
        return true;
    }

    public static string[] LegacyVariants(string normalized)
    {
        var nationalNumber = normalized[2..];
        return [$"+{normalized}", normalized, $"0{nationalNumber}"];
    }
}
