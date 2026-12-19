using Njord.Domain.Instruments.Conventions;

namespace Njord.Domain.Instruments.Terms;

/// <summary>A leg paying a reference rate plus a spread.</summary>
public sealed record FloatingLeg : SwapLeg
{
    /// <summary>Creates a floating leg.</summary>
    /// <exception cref="ArgumentException">
    /// The currency is undefined, a convention is not set, the index is missing, or its currency differs from the leg's.
    /// </exception>
    public FloatingLeg(
        Currency currency,
        CouponFrequency paymentFrequency,
        DayCountConvention dayCount,
        BusinessDayConvention paymentAdjustment,
        RateIndex index,
        decimal spread,
        RateCompounding compounding)
        : base(currency, paymentFrequency, dayCount, paymentAdjustment)
    {
        Index = Guard.NotNull(index);
        if (index.Currency != currency)
        {
            throw new ArgumentException($"The index {index} is in {index.Currency}, the leg in {currency}.", nameof(index));
        }

        Spread = spread;
        Compounding = Guard.Defined(compounding);
    }

    /// <summary>Reference rate.</summary>
    public RateIndex Index { get; }

    /// <summary>Spread over the index as a fraction; may be negative. On a standard basis swap, the quote.</summary>
    public decimal Spread { get; }

    /// <summary>One fixing per period, or overnight fixings compounded.</summary>
    public RateCompounding Compounding { get; }
}
