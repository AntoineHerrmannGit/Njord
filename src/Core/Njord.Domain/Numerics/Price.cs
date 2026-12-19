namespace Njord.Domain.Numerics;

/// <summary>
/// A price in fixed point with a global scale of 10⁻⁹ (ADR-009): <see cref="Raw"/> = 101 250 000 000 means 101.25.
/// The value reads on its own, without its instrument; the tick size of the instrument validates and rounds it.
/// Arithmetic and comparison never throw and never allocate, so they are safe on the hot path; overflow wraps, and
/// ranges are validated at the boundaries. Conversions to and from <see cref="decimal"/>, <see cref="double"/> and
/// text are for boundaries only.
/// </summary>
/// <param name="Raw">Price in units of 10⁻⁹; <see cref="long.MinValue"/> is reserved for <see cref="Undefined"/>.</param>
public readonly record struct Price(long Raw) : IComparable<Price>
{
    /// <summary>Raw units in one unit of price.</summary>
    public const long Scale = 1_000_000_000;

    /// <summary>Number of decimal places a price can carry.</summary>
    public const int DecimalPlaces = 9;

    private const long UndefinedRaw = long.MinValue;

    /// <summary>Zero.</summary>
    public static Price Zero
        => default;

    #region Undefined price

    /// <summary>
    /// No price, e.g. the limit of a market order or an empty side of the book. A sentinel rather than
    /// <c>Price?</c>, so slots keep a fixed 8-byte layout. Arithmetic on it is meaningless: check
    /// <see cref="IsDefined"/> first. It compares lower than every defined price.
    /// </summary>
    public static Price Undefined
        => new(UndefinedRaw);

    /// <summary>False for <see cref="Undefined"/>.</summary>
    public bool IsDefined
        => Raw != UndefinedRaw;

    #endregion

    #region Arithmetic

    /// <summary>Sum of two prices, e.g. a price plus an offset.</summary>
    public static Price operator +(Price left, Price right)
        => new(left.Raw + right.Raw);

    /// <summary>Difference of two prices, e.g. a spread.</summary>
    public static Price operator -(Price left, Price right)
        => new(left.Raw - right.Raw);

    /// <summary>The opposite price.</summary>
    public static Price operator -(Price price)
        => new(-price.Raw);

    /// <summary>The price <paramref name="factor"/> times larger, e.g. a number of ticks.</summary>
    public static Price operator *(Price price, long factor)
        => new(price.Raw * factor);

    #endregion

    #region Ordering

    /// <summary>True when <paramref name="left"/> is lower than <paramref name="right"/>.</summary>
    public static bool operator <(Price left, Price right)
        => left.Raw < right.Raw;

    /// <summary>True when <paramref name="left"/> is higher than <paramref name="right"/>.</summary>
    public static bool operator >(Price left, Price right)
        => left.Raw > right.Raw;

    /// <summary>True when <paramref name="left"/> is not higher than <paramref name="right"/>.</summary>
    public static bool operator <=(Price left, Price right)
        => left.Raw <= right.Raw;

    /// <summary>True when <paramref name="left"/> is not lower than <paramref name="right"/>.</summary>
    public static bool operator >=(Price left, Price right)
        => left.Raw >= right.Raw;

    /// <summary>The lower of two prices.</summary>
    public static Price Min(Price left, Price right)
        => left.Raw <= right.Raw ? left : right;

    /// <summary>The higher of two prices.</summary>
    public static Price Max(Price left, Price right)
        => left.Raw >= right.Raw ? left : right;

    /// <inheritdoc />
    public int CompareTo(Price other)
        => Raw.CompareTo(other.Raw);

    #endregion

    #region Boundary conversions

    /// <summary>Converts a decimal exactly.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Out of range, or more than nine decimal places.</exception>
    public static Price FromDecimal(decimal value)
        => new(FixedPoint.FromDecimal(value, Scale, nameof(Price)));

    /// <summary>Converts a double, rounded to nine decimal places with <paramref name="rounding"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Not finite, or out of range.</exception>
    public static Price FromDouble(double value, MidpointRounding rounding = MidpointRounding.ToEven)
        => new(FixedPoint.FromDouble(value, Scale, rounding, nameof(Price)));

    /// <summary>Parses invariant text such as <c>-101.25</c>; false if malformed, out of range or too fine.</summary>
    public static bool TryParse(ReadOnlySpan<char> text, out Price price)
    {
        var parsed = FixedPoint.TryParse(text, Scale, out var raw) && raw != UndefinedRaw;
        price = parsed ? new Price(raw) : Undefined;
        return parsed;
    }

    /// <summary>Exact decimal value.</summary>
    /// <exception cref="InvalidOperationException">The price is <see cref="Undefined"/>.</exception>
    public decimal ToDecimal()
        => IsDefined ? FixedPoint.ToDecimal(Raw, Scale) : throw new InvalidOperationException("An undefined price has no value.");

    /// <summary>Nearest double, for pricing and analytics; <see cref="double.NaN"/> when undefined.</summary>
    public double ToDouble()
        => IsDefined ? FixedPoint.ToDouble(Raw, Scale) : double.NaN;

    /// <summary>Invariant text without trailing zeros, e.g. <c>101.25</c>; <c>Undefined</c> when undefined.</summary>
    public override string ToString()
        => IsDefined ? FixedPoint.ToText(Raw, Scale) : nameof(Undefined);

    #endregion
}
