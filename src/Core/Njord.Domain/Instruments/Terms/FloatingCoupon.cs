using Njord.Domain.Instruments.Conventions;

namespace Njord.Domain.Instruments.Terms;

/// <summary>A coupon indexed on a reference rate plus a spread, fixed a number of days before each period.</summary>
public sealed record FloatingCoupon : CouponTerms
{
    /// <summary>Creates a floating coupon.</summary>
    /// <exception cref="ArgumentException">The index is missing, the frequency is not set, or the fixing lag is negative.</exception>
    public FloatingCoupon(RateIndex index, decimal spread, CouponFrequency frequency, int fixingLagDays)
    {
        Index = Guard.NotNull(index);
        Spread = spread;
        Frequency = Guard.Defined(frequency);
        FixingLagDays = Guard.NonNegative(fixingLagDays);
    }

    /// <summary>Reference rate.</summary>
    public RateIndex Index { get; }

    /// <summary>Spread over the index as a fraction, e.g. 0.0045 for 45 basis points; may be negative.</summary>
    public decimal Spread { get; }

    /// <summary>Payments per year.</summary>
    public CouponFrequency Frequency { get; }

    /// <summary>Business days between the fixing and the start of the period.</summary>
    public int FixingLagDays { get; }
}
