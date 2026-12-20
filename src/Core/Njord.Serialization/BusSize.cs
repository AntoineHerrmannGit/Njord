using System.Text;

namespace Njord.Serialization;

/// <summary>Sizes, in bytes, of the values written by <see cref="BusWriter"/> (docs/04-protocole-bus.md).</summary>
public static class BusSize
{
    /// <summary>A boolean, a presence flag or a byte.</summary>
    public const int OneByte = 1;

    /// <summary>A 16-bit integer or a character.</summary>
    public const int TwoBytes = 2;

    /// <summary>A 32-bit integer or floating-point number, or a date (day number).</summary>
    public const int FourBytes = 4;

    /// <summary>A 64-bit integer or floating-point number, a time of day or a duration (ticks).</summary>
    public const int EightBytes = 8;

    /// <summary>A 128-bit integer, a decimal or a GUID.</summary>
    public const int SixteenBytes = 16;

    /// <summary>The count of a list or the length of a string: a 32-bit integer.</summary>
    public const int Count = FourBytes;

    /// <summary>A string: its UTF-8 length as a 32-bit integer, then its UTF-8 bytes.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is null.</exception>
    public static int OfString(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return Count + Encoding.UTF8.GetByteCount(value);
    }

    /// <summary>A string that may be null: a null string is written as the length -1, with no bytes.</summary>
    public static int OfNullableString(string? value)
    {
        if (value is null)
        {
            return Count;
        }

        return OfString(value);
    }
}
