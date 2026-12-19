namespace Njord.Domain.Instruments;

/// <summary>
/// Validates a Financial Instrument Global Identifier (FIGI): twelve characters, the third being <c>G</c>, consonants
/// and digits only (no vowels), and a final check digit computed with the modified Luhn algorithm of the standard.
/// </summary>
internal static class FigiCode
{
    private const int Length = 12;
    private const char ThirdCharacter = 'G';

    /// <summary>True when <paramref name="value"/> is a well-formed FIGI with a correct check digit.</summary>
    public static bool IsValid(ReadOnlySpan<char> value)
    {
        if (value.Length != Length || value[2] != ThirdCharacter || !char.IsAsciiDigit(value[^1]))
        {
            return false;
        }

        var sum = 0;
        for (var index = 0; index < Length - 1; index++)
        {
            var character = value[index];
            if (!IsAllowed(character))
            {
                return false;
            }

            var characterValue = char.IsAsciiDigit(character) ? character - '0' : character - 'A' + 10;
            if (index % 2 == 1)
            {
                characterValue *= 2;
            }

            sum += (characterValue / 10) + (characterValue % 10);
        }

        return (10 - (sum % 10)) % 10 == value[^1] - '0';
    }

    private static bool IsAllowed(char character)
        => char.IsAsciiDigit(character) || (char.IsAsciiLetterUpper(character) && "AEIOU".IndexOf(character) < 0);
}
