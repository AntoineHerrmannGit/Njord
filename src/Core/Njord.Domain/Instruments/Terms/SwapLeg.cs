using Njord.Domain.Instruments.Conventions;

namespace Njord.Domain.Instruments.Terms;

/// <summary>One side of a swap: its currency and payment conventions.</summary>
public abstract record SwapLeg
{
    /// <summary>Creates the common part of a leg.</summary>
    /// <exception cref="ArgumentException">The currency is undefined, or a convention is not set.</exception>
    protected SwapLeg(
        Currency currency, CouponFrequency paymentFrequency, DayCountConvention dayCount, BusinessDayConvention paymentAdjustment)
    {
        if (!currency.IsDefined)
        {
            throw new ArgumentException("A swap leg needs a currency.", nameof(currency));
        }

        Currency = currency;
        PaymentFrequency = Guard.Defined(paymentFrequency);
        DayCount = Guard.Defined(dayCount);
        PaymentAdjustment = Guard.Defined(paymentAdjustment);
    }

    /// <summary>Currency of the leg's notional and payments.</summary>
    public Currency Currency { get; }

    /// <summary>Payments per year.</summary>
    public CouponFrequency PaymentFrequency { get; }

    /// <summary>Day count of the leg.</summary>
    public DayCountConvention DayCount { get; }

    /// <summary>How payment dates falling on holidays are moved.</summary>
    public BusinessDayConvention PaymentAdjustment { get; }
}
