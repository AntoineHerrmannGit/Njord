using System.Globalization;

namespace Njord.Domain.Numerics;

/// <summary>
/// A price multiplied by a quantity, in fixed point with a scale of 10⁻¹⁵ on 128 bits, so the product is exact and
/// cannot overflow. On the hot path it is compared, without any division, to risk limits converted to the same scale
/// beforehand. Rounding to an amount of currency is done outside the hot path.
/// </summary>
/// <param name="Raw">Notional in units of 10⁻¹⁵ of the quote currency.</param>
public readonly record struct Notional(Int128 Raw) : IComparable<Notional>
{
    private const decimal DecimalScale = 1_000_000_000_000_000m;
    private const decimal DecimalLimit = decimal.MaxValue / DecimalScale;

    /// <summary>Raw units in one unit of currency: the price scale times the quantity scale.</summary>
    public static readonly Int128 Scale = (Int128)Price.Scale * Quantity.Scale;

    /// <summary>Zero.</summary>
    public static Notional Zero
        => default;

    /// <summary>Exact notional of <paramref name="quantity"/> at <paramref name="price"/>; the price must be defined.</summary>
    public static Notional Of(Price price, Quantity quantity)
        => new(Math.BigMul(price.Raw, quantity.Raw));

    /// <summary>Size of the notional, whatever its sign, e.g. to compare a sell order to a limit.</summary>
    public static Notional Abs(Notional notional)
        => new(Int128.Abs(notional.Raw));

    #region Exposure aggregation

    /// <summary>Sum of two notionals.</summary>
    public static Notional operator +(Notional left, Notional right)
        => new(left.Raw + right.Raw);

    /// <summary>Difference of two notionals.</summary>
    public static Notional operator -(Notional left, Notional right)
        => new(left.Raw - right.Raw);

    /// <summary>The opposite notional.</summary>
    public static Notional operator -(Notional notional)
        => new(-notional.Raw);

    #endregion

    #region Limit checks

    /// <summary>True when <paramref name="left"/> is smaller than <paramref name="right"/>.</summary>
    public static bool operator <(Notional left, Notional right)
        => left.Raw < right.Raw;

    /// <summary>True when <paramref name="left"/> is larger than <paramref name="right"/>.</summary>
    public static bool operator >(Notional left, Notional right)
        => left.Raw > right.Raw;

    /// <summary>True when <paramref name="left"/> is not larger than <paramref name="right"/>.</summary>
    public static bool operator <=(Notional left, Notional right)
        => left.Raw <= right.Raw;

    /// <summary>True when <paramref name="left"/> is not smaller than <paramref name="right"/>.</summary>
    public static bool operator >=(Notional left, Notional right)
        => left.Raw >= right.Raw;

    /// <inheritdoc />
    public int CompareTo(Notional other)
        => Raw.CompareTo(other.Raw);

    #endregion

    #region Boundary conversions

    /// <summary>Converts an amount exactly, e.g. a risk limit loaded from configuration.</summary>
    /// <exception cref="ArgumentOutOfRangeException">More than fifteen decimal places, or beyond ± 79 trillion.</exception>
    public static Notional FromDecimal(decimal value)
    {
        if (value > DecimalLimit || value < -DecimalLimit || value * DecimalScale != decimal.Truncate(value * DecimalScale))
        {
            throw new ArgumentOutOfRangeException(
                nameof(value), value, "A notional must be within range and have at most 15 decimal places.");
        }

        return new((Int128)(value * DecimalScale));
    }

    /// <summary>Exact decimal value.</summary>
    /// <exception cref="OverflowException">Beyond the range of <see cref="decimal"/> (± 79 trillion).</exception>
    public decimal ToDecimal()
    {
        var whole = Int128.DivRem(Raw, Scale);
        return (decimal)whole.Quotient + ((decimal)whole.Remainder / (decimal)Scale);
    }

    /// <summary>Invariant text without trailing zeros, e.g. <c>253125.5</c>.</summary>
    public override string ToString()
        => ToDecimal().ToString("0.###############", CultureInfo.InvariantCulture);

    #endregion
}
