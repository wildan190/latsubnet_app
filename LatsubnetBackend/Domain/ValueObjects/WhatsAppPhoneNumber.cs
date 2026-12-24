namespace LatsubnetBackend.Domain.ValueObjects;

public static class WhatsAppPhoneNumber
{
    private static readonly string[] SupportedCallingCodes = ["967", "966", "62", "60", "20"];

    public static bool TryNormalize(string? value, out string normalized)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var input = value.Trim();
        if (input.StartsWith("00", StringComparison.Ordinal))
        {
            input = input[2..];
        }
        else if (input.StartsWith('+'))
        {
            input = input[1..];
        }

        if (input.Any(character =>
                !char.IsAsciiDigit(character) &&
                !char.IsWhiteSpace(character) &&
                character is not '-' and not '(' and not ')' and not '.'))
        {
            return false;
        }

        var digits = new string(input.Where(char.IsAsciiDigit).ToArray());
        var callingCode = SupportedCallingCodes.FirstOrDefault(code => digits.StartsWith(code, StringComparison.Ordinal));
        if (callingCode is null || digits.Length > 15)
        {
            return false;
        }

        var nationalNumber = digits[callingCode.Length..];
        if (!IsSupportedMobileNumber(callingCode, nationalNumber))
        {
            return false;
        }

        normalized = digits;
        return true;
    }

    public static string[] LegacyVariants(string normalized)
    {
        var callingCode = SupportedCallingCodes.FirstOrDefault(code => normalized.StartsWith(code, StringComparison.Ordinal))
            ?? throw new ArgumentException("Nomor telepon tidak menggunakan kode negara yang didukung.", nameof(normalized));
        var nationalNumber = normalized[callingCode.Length..];
        return [$"+{normalized}", normalized, $"0{nationalNumber}"];
    }

    private static bool IsSupportedMobileNumber(string callingCode, string nationalNumber)
    {
        return callingCode switch
        {
            "62" => nationalNumber.Length is >= 8 and <= 13 && nationalNumber.StartsWith('8'),
            "60" => nationalNumber.Length is 9 or 10 && nationalNumber.StartsWith('1'),
            "967" => nationalNumber.Length == 9 && nationalNumber.StartsWith('7'),
            "966" => nationalNumber.Length == 9 && nationalNumber.StartsWith('5'),
            "20" => nationalNumber.Length == 10 &&
                    nationalNumber.StartsWith('1') &&
                    nationalNumber[1] is '0' or '1' or '2' or '5',
            _ => false
        };
    }
}
