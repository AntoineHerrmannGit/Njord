namespace Njord.Domain.Numerics;

/// <summary>
/// A quantity in fixed point with a global scale of 10⁻⁶ (ADR-009): shares, contracts, or units of base currency.
/// Signed, so it also expresses positions; an order quantity must be positive. Arithmetic and comparison never throw
/// and never allocate, so they are safe on the hot path; overflow wraps, and ranges are validated at the boundaries.
/// </summary>
/// <param name="Raw">Quantity in units of 10⁻⁶.</param>
public readonly record struct Quantity(long Raw) : IComparable<Quantity>
{
    /// <summary>Raw units in one unit of quantity.</summary>
    public const long Scale = 1_000_000;

    /// <summary>Number of decimal places a quantity can carry.</summary>
    public const int DecimalPlaces = 6;

    /// <summary>Zero.</summary>
    public static Quantity Zero
        => default;

    /// <summary>True when strictly greater than zero, as an order quantity must be.</summary>
    public bool IsPositive
        => Raw > 0;

    #region Arithmetic

    /// <summary>Sum of two quantities, e.g. a position plus a fill.</summary>
    public static Quantity operator +(Quantity left, Quantity right)
        => new(left.Raw + right.Raw);

    /// <summary>Difference of two quantities, e.g. the quantity left to fill.</summary>
    public static Quantity operator -(Quantity left, Quantity right)
        => new(left.Raw - right.Raw);

    /// <summary>The opposite quantity, e.g. the position to close.</summary>
    public static Quantity operator -(Quantity quantity)
        => new(-quantity.Raw);

    /// <summary>The quantity <paramref name="factor"/> times larger, e.g. a number of lots.</summary>
    public static Quantity operator *(Quantity quantity, long factor)
        => new(quantity.Raw * factor);

    /// <summary>Size of the quantity, whatever its sign.</summary>
    public static Quantity Abs(Quantity quantity)
        => new(Math.Abs(quantity.Raw));

    #endregion

    #region Ordering

    /// <summary>True when <paramref name="left"/> is smaller than <paramref name="right"/>.</summary>
    public static bool operator <(Quantity left, Quantity right)
        => left.Raw < right.Raw;

    /// <summary>True when <paramref name="left"/> is larger than <paramref name="right"/>.</summary>
    public static bool operator >(Quantity left, Quantity right)
        => left.Raw > right.Raw;

    /// <summary>True when <paramref name="left"/> is not larger than <paramref name="right"/>.</summary>
    public static bool operator <=(Quantity left, Quantity right)
        => left.Raw <= right.Raw;

    /// <summary>True when <paramref name="left"/> is not smaller than <paramref name="right"/>.</summary>
    public static bool operator >=(Quantity left, Quantity right)
        => left.Raw >= right.Raw;

    /// <summary>The smaller of two quantities, e.g. the quantity a fill can take.</summary>
    public static Quantity Min(Quantity left, Quantity right)
        => left.Raw <= right.Raw ? left : right;

    /// <summary>The larger of two quantities.</summary>
    public static Quantity Max(Quantity left, Quantity right)
        => left.Raw >= right.Raw ? left : right;

    /// <inheritdoc />
    public int CompareTo(Quantity other)
        => Raw.CompareTo(other.Raw);

    #endregion

    #region Boundary conversions

    /// <summary>Converts a decimal exactly.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Out of range, or more than six decimal places.</exception>
    public static Quantity FromDecimal(decimal value)
        => new(FixedPoint.FromDecimal(value, Scale, nameof(Quantity)));

    /// <summary>Converts a double, rounded to six decimal places with <paramref name="rounding"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Not finite, or out of range.</exception>
    public static Quantity FromDouble(double value, MidpointRounding rounding = MidpointRounding.ToEven)
        => new(FixedPoint.FromDouble(value, Scale, rounding, nameof(Quantity)));

    /// <summary>Parses invariant text such as <c>1500.5</c>; false if malformed, out of range or too fine.</summary>
    public static bool TryParse(ReadOnlySpan<char> text, out Quantity quantity)
    {
        var parsed = FixedPoint.TryParse(text, Scale, out var raw);
        quantity = new Quantity(raw);
        return parsed;
    }

    /// <summary>Exact decimal value.</summary>
    public decimal ToDecimal()
        => FixedPoint.ToDecimal(Raw, Scale);

    /// <summary>Nearest double, for analytics.</summary>
    public double ToDouble()
        => FixedPoint.ToDouble(Raw, Scale);

    /// <summary>Invariant text without trailing zeros, e.g. <c>1500.5</c>.</summary>
    public override string ToString()
        => FixedPoint.ToText(Raw, Scale);

    #endregion
}
