namespace Njord.Domain.Rates;

/// <summary>
/// The interest rates of one currency on one day, by maturity (DATA-11): what a pricing model discounts with, whatever
/// the way the curve was published. Rates are continuously compounded fractions per year: 0.0325 is 3.25 %. Maturities
/// are in years, see <see cref="CurveTime"/>. Immutable; off the hot path.
/// </summary>
public abstract class RateCurve
{
    /// <summary>Creates a curve.</summary>
    /// <param name="minimumYears">The shortest maturity published.</param>
    /// <param name="maximumYears">The longest maturity published.</param>
    /// <exception cref="ArgumentOutOfRangeException">The maturities are not finite, negative or in the wrong order.</exception>
    protected RateCurve(double minimumYears, double maximumYears)
    {
        if (!double.IsFinite(minimumYears) || minimumYears < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(minimumYears), minimumYears, "The shortest maturity cannot be negative.");
        }

        if (!double.IsFinite(maximumYears) || maximumYears <= 0 || maximumYears < minimumYears)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumYears), maximumYears, "The longest maturity must be positive, and not before the shortest.");
        }

        MinimumYears = minimumYears;
        MaximumYears = maximumYears;
    }

    /// <summary>The shortest maturity published. Shorter ones are answered, from the shape of the curve, with less confidence.</summary>
    public double MinimumYears { get; }

    /// <summary>The longest maturity published. Longer ones are refused, never guessed.</summary>
    public double MaximumYears { get; }

    /// <summary>The zero-coupon rate of <paramref name="years"/>, continuously compounded, as a fraction.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="years"/> is negative or beyond <see cref="MaximumYears"/>.</exception>
    public double ZeroRateAt(double years)
    {
        if (!double.IsFinite(years) || years < 0 || years > MaximumYears)
        {
            throw new ArgumentOutOfRangeException(nameof(years), years, $"The curve goes from 0 to {MaximumYears} years.");
        }

        return ComputeZeroRate(years);
    }

    /// <summary>The value today of 1 paid in <paramref name="years"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="years"/> is negative or beyond <see cref="MaximumYears"/>.</exception>
    public double DiscountFactorAt(double years)
        => Math.Exp(-ZeroRateAt(years) * years);

    /// <summary>The rate between two maturities implied by the curve, continuously compounded, as a fraction.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A maturity is outside the curve, or the end is not after the start.</exception>
    public double ForwardRateBetween(double startYears, double endYears)
    {
        if (endYears <= startYears)
        {
            throw new ArgumentOutOfRangeException(nameof(endYears), endYears, "The end must be after the start.");
        }

        var start = ZeroRateAt(startYears) * startYears;
        var end = ZeroRateAt(endYears) * endYears;
        return (end - start) / (endYears - startYears);
    }

    /// <summary>True when <paramref name="other"/> was published with exactly the same figures; false after a revision.</summary>
    public abstract bool HasSameFiguresAs(RateCurve other);

    /// <summary>The zero-coupon rate of a maturity already checked, from 0 to <see cref="MaximumYears"/>.</summary>
    protected abstract double ComputeZeroRate(double years);
}
