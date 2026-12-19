using System.Globalization;

namespace Njord.Domain.Numerics;

/// <summary>
/// The cash value of a quantity at a price: price × quantity × multiplier, exact in fixed point with a scale of 10⁻²¹ on
/// 128 bits (about ± 1.7 × 10¹⁷ units of currency). Computed and compared on the hot path without division nor
/// allocation; risk limits are converted to this scale beforehand, and rounding to an amount of currency is done
/// outside the hot path.
/// </summary>
/// <param name="Raw">Exposure in units of 10⁻²¹ of the instrument currency.</param>
public readonly record struct Exposure(Int128 Raw) : IComparable<Exposure>
{
    private static readonly Int128 _scale = Notional.Scale * Multiplier.Scale;
    private static readonly decimal _decimalScale = (decimal)_scale;
    private static readonly decimal _maxWholeUnits = (decimal)(Int128.MaxValue / _scale);

    /// <summary>Zero.</summary>
    public static Exposure Zero
        => default;

    /// <summary>Raw units in one unit of currency.</summary>
    public static Int128 Scale
        => _scale;

    /// <summary>Exact exposure of <paramref name="quantity"/> at <paramref name="price"/>; the price must be defined.</summary>
    public static Exposure Of(Price price, Quantity quantity, Multiplier multiplier)
        => new(Math.BigMul(price.Raw, quantity.Raw) * multiplier.Raw);

    /// <summary>Size of the exposure, whatever its sign.</summary>
    public static Exposure Abs(Exposure exposure)
        => new(Int128.Abs(exposure.Raw));

    #region Exposure aggregation

    /// <summary>Sum of two exposures.</summary>
    public static Exposure operator +(Exposure left, Exposure right)
        => new(left.Raw + right.Raw);

    /// <summary>Difference of two exposures.</summary>
    public static Exposure operator -(Exposure left, Exposure right)
        => new(left.Raw - right.Raw);

    /// <summary>The opposite exposure.</summary>
    public static Exposure operator -(Exposure exposure)
        => new(-exposure.Raw);

    #endregion

    #region Limit checks

    /// <summary>True when <paramref name="left"/> is smaller than <paramref name="right"/>.</summary>
    public static bool operator <(Exposure left, Exposure right)
        => left.Raw < right.Raw;

    /// <summary>True when <paramref name="left"/> is larger than <paramref name="right"/>.</summary>
    public static bool operator >(Exposure left, Exposure right)
        => left.Raw > right.Raw;

    /// <summary>True when <paramref name="left"/> is not larger than <paramref name="right"/>.</summary>
    public static bool operator <=(Exposure left, Exposure right)
        => left.Raw <= right.Raw;

    /// <summary>True when <paramref name="left"/> is not smaller than <paramref name="right"/>.</summary>
    public static bool operator >=(Exposure left, Exposure right)
        => left.Raw >= right.Raw;

    /// <inheritdoc />
    public int CompareTo(Exposure other)
        => Raw.CompareTo(other.Raw);

    #endregion

    #region Boundary conversions

    /// <summary>Converts an amount exactly, e.g. a risk limit loaded from configuration.</summary>
    /// <exception cref="ArgumentOutOfRangeException">More than 21 decimal places, or beyond ± 1.7 × 10¹⁷.</exception>
    public static Exposure FromDecimal(decimal value)
    {
        var whole = decimal.Truncate(value);
        var fractionScaled = (value - whole) * _decimalScale;
        if (decimal.Abs(whole) > _maxWholeUnits || fractionScaled != decimal.Truncate(fractionScaled))
        {
            throw new ArgumentOutOfRangeException(
                nameof(value), value, "An exposure must be within ± 1.7e17 and have at most 21 decimal places.");
        }

        return new(((Int128)whole * _scale) + (Int128)fractionScaled);
    }

    /// <summary>Exact decimal value.</summary>
    public decimal ToDecimal()
    {
        var (quotient, remainder) = Int128.DivRem(Raw, _scale);
        return (decimal)quotient + ((decimal)remainder / _decimalScale);
    }

    /// <summary>Invariant text without trailing zeros, e.g. <c>9950</c>.</summary>
    public override string ToString()
        => ToDecimal().ToString("0.#####################", CultureInfo.InvariantCulture);

    #endregion
}
