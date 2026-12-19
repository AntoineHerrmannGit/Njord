using Njord.Domain.Instruments.Conventions;

namespace Njord.Domain.Instruments.Terms;

/// <summary>A fixed coupon rate, paid at a regular frequency.</summary>
public sealed record FixedCoupon : CouponTerms
{
    /// <summary>Creates a fixed coupon.</summary>
    /// <exception cref="ArgumentException">The rate is negative, or the frequency is not set.</exception>
    public FixedCoupon(decimal rate, CouponFrequency frequency)
    {
        if (rate < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(rate), rate, "A coupon rate cannot be negative.");
        }

        Rate = rate;
        Frequency = Guard.Defined(frequency);
    }

    /// <summary>Annual rate as a fraction, e.g. 0.035 for 3.5 %.</summary>
    public decimal Rate { get; }

    /// <summary>Payments per year.</summary>
    public CouponFrequency Frequency { get; }
}
