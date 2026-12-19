using System.Globalization;

namespace Njord.Domain.Numerics;

/// <summary>
/// Conversions between a fixed-point raw <see cref="long"/> and <see cref="decimal"/>, <see cref="double"/> or text,
/// shared by the fixed-point types. Boundary code only: these methods may allocate and the throwing ones may throw.
/// </summary>
internal static class FixedPoint
{
    /// <summary>Converts <paramref name="value"/> exactly; false if it is out of range or finer than the scale.</summary>
    public static bool TryFromDecimal(decimal value, long scale, out long raw)
    {
        raw = 0;
        var limit = decimal.Divide(long.MaxValue, scale);
        if (value > limit || value < -limit)
        {
            return false;
        }

        var scaled = value * scale;
        if (scaled != decimal.Truncate(scaled))
        {
            return false;
        }

        raw = (long)scaled;
        return true;
    }

    /// <summary>Converts <paramref name="value"/> exactly.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is out of range or finer than the scale.</exception>
    public static long FromDecimal(decimal value, long scale, string typeName)
        => TryFromDecimal(value, scale, out var raw)
            ? raw
            : throw new ArgumentOutOfRangeException(
                nameof(value), value, $"{typeName} must be within range and have at most {DecimalPlaces(scale)} decimal places.");

    /// <summary>Exact decimal value of <paramref name="raw"/>.</summary>
    public static decimal ToDecimal(long raw, long scale)
        => decimal.Divide(raw, scale);

    /// <summary>Converts a <see cref="double"/>, rounded to the scale with <paramref name="rounding"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not finite or out of range.</exception>
    public static long FromDouble(double value, long scale, MidpointRounding rounding, string typeName)
    {
        var scaled = Math.Round(value * scale, rounding);
        if (!double.IsFinite(scaled) || scaled >= long.MaxValue || scaled <= -long.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(value), value, $"{typeName} out of range.");
        }

        return (long)scaled;
    }

    /// <summary>Nearest <see cref="double"/> of <paramref name="raw"/>.</summary>
    public static double ToDouble(long raw, long scale)
        => (double)raw / scale;

    /// <summary>Parses invariant decimal text such as <c>-101.25</c>; false if malformed, out of range or too fine.</summary>
    public static bool TryParse(ReadOnlySpan<char> text, long scale, out long raw)
    {
        raw = 0;
        const NumberStyles styles = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;
        return decimal.TryParse(text, styles, CultureInfo.InvariantCulture, out var value)
            && TryFromDecimal(value, scale, out raw);
    }

    /// <summary>Invariant decimal text without trailing zeros, such as <c>101.25</c>.</summary>
    public static string ToText(long raw, long scale)
        => ToDecimal(raw, scale).ToString("0." + new string('#', DecimalPlaces(scale)), CultureInfo.InvariantCulture);

    private static int DecimalPlaces(long scale)
        => (int)Math.Log10(scale);
}
