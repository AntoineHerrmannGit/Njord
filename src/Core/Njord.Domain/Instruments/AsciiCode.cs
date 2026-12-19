namespace Njord.Domain.Instruments;

/// <summary>
/// Packs short fixed-length ASCII codes (MIC, ISO 4217) into an integer, first character in the highest byte so that
/// integer order is alphabetical order. Lets codes live on the hot path without strings.
/// </summary>
internal static class AsciiCode
{
    private const int BitsPerCharacter = 8;

    /// <summary>Packs <paramref name="text"/>; false if its length differs or a character is not allowed.</summary>
    public static bool TryPack(ReadOnlySpan<char> text, int length, bool allowDigits, out uint packed)
    {
        packed = 0;
        if (text.Length != length)
        {
            return false;
        }

        foreach (var character in text)
        {
            if (!char.IsAsciiLetterUpper(character) && !(allowDigits && char.IsAsciiDigit(character)))
            {
                packed = 0;
                return false;
            }

            packed = (packed << BitsPerCharacter) | character;
        }

        return true;
    }

    /// <summary>The text of a packed code.</summary>
    public static string Unpack(uint packed, int length)
        => string.Create(length, packed, static (characters, code) =>
        {
            for (var index = characters.Length - 1; index >= 0; index--)
            {
                characters[index] = (char)(code & 0xFF);
                code >>= BitsPerCharacter;
            }
        });
}
