namespace Njord.Domain.Instruments;

/// <summary>
/// Validates an ISO 6166 ISIN: two-letter country code, nine alphanumeric characters, one check digit computed with
/// the Luhn algorithm over the digits obtained by replacing each letter with its value (A = 10 … Z = 35).
/// </summary>
internal static class IsinCode
{
    private const int Length = 12;
    private const int MaxExpandedDigits = Length * 2;

    /// <summary>True when <paramref name="value"/> is a well-formed ISIN with a correct check digit.</summary>
    public static bool IsValid(ReadOnlySpan<char> value)
    {
        if (value.Length != Length || !char.IsAsciiLetterUpper(value[0]) || !char.IsAsciiLetterUpper(value[1])
            || !char.IsAsciiDigit(value[^1]))
        {
            return false;
        }

        Span<byte> digits = stackalloc byte[MaxExpandedDigits];
        var count = 0;
        foreach (var character in value)
        {
            if (char.IsAsciiDigit(character))
            {
                digits[count++] = (byte)(character - '0');
            }
            else if (char.IsAsciiLetterUpper(character))
            {
                var letterValue = character - 'A' + 10;
                digits[count++] = (byte)(letterValue / 10);
                digits[count++] = (byte)(letterValue % 10);
            }
            else
            {
                return false;
            }
        }

        return LuhnSum(digits[..count]) % 10 == 0;
    }

    private static int LuhnSum(ReadOnlySpan<byte> digits)
    {
        var sum = 0;
        for (var position = 0; position < digits.Length; position++)
        {
            int digit = digits[digits.Length - 1 - position];
            if (position % 2 == 1)
            {
                digit *= 2;
                digit = digit > 9 ? digit - 9 : digit;
            }

            sum += digit;
        }

        return sum;
    }
}
