using Njord.Domain.Instruments.Conventions;

namespace Njord.Domain.Instruments.Terms;

/// <summary>A leg paying a fixed rate; on a standard swap, that rate is the quote.</summary>
public sealed record FixedLeg : SwapLeg
{
    /// <summary>Creates a fixed leg.</summary>
    /// <exception cref="ArgumentException">The currency is undefined, or a convention is not set.</exception>
    public FixedLeg(
        Currency currency, CouponFrequency paymentFrequency, DayCountConvention dayCount, BusinessDayConvention paymentAdjustment)
        : base(currency, paymentFrequency, dayCount, paymentAdjustment)
    {
    }
}
