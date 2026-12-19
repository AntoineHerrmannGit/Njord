namespace Njord.Domain.Numerics;

/// <summary>
/// A contract multiplier in fixed point with a scale of 10⁻⁶: the value of one point of price for one unit of quantity,
/// e.g. 50 for an E-mini S&amp;P future. The hot-path form of the decimal multiplier of the trading rules, converted
/// exactly once per session.
/// </summary>
/// <param name="Raw">Multiplier in units of 10⁻⁶.</param>
public readonly record struct Multiplier(long Raw)
{
    /// <summary>Raw units in one unit of multiplier.</summary>
    public const long Scale = 1_000_000;

    /// <summary>A multiplier of one, as for shares and FX.</summary>
    public static Multiplier One
        => new(Scale);

    /// <summary>Converts a decimal exactly; false if it is out of range or has more than six decimal places.</summary>
    public static bool TryFromDecimal(decimal value, out Multiplier multiplier)
    {
        var converted = FixedPoint.TryFromDecimal(value, Scale, out var raw);
        multiplier = new Multiplier(raw);
        return converted;
    }

    /// <summary>Exact decimal value.</summary>
    public decimal ToDecimal()
        => FixedPoint.ToDecimal(Raw, Scale);

    /// <summary>Invariant text without trailing zeros, e.g. <c>12.5</c>.</summary>
    public override string ToString()
        => FixedPoint.ToText(Raw, Scale);
}
