namespace Njord.Domain.Instruments.Conventions;

/// <summary>
/// A reference interest rate that floating coupons and swap legs are indexed on, e.g. <c>ESTR</c>, <c>SOFR</c> or
/// <c>EURIBOR-6M</c>.
/// </summary>
public sealed record RateIndex
{
    /// <summary>Creates a rate index.</summary>
    /// <exception cref="ArgumentException">A field is blank, undefined or not set.</exception>
    public RateIndex(string code, Currency currency, Tenor tenor, DayCountConvention dayCount)
    {
        if (!currency.IsDefined)
        {
            throw new ArgumentException("A rate index needs a currency.", nameof(currency));
        }

        if (!tenor.IsDefined)
        {
            throw new ArgumentException("A rate index needs a tenor.", nameof(tenor));
        }

        Code = Guard.Code(code);
        Currency = currency;
        Tenor = tenor;
        DayCount = Guard.Defined(dayCount);
    }

    /// <summary>Market code, e.g. <c>EURIBOR-6M</c>.</summary>
    public string Code { get; }

    /// <summary>Currency of the rate.</summary>
    public Currency Currency { get; }

    /// <summary>Term of the rate: <c>1D</c> for overnight rates, <c>6M</c> for Euribor 6 months.</summary>
    public Tenor Tenor { get; }

    /// <summary>Day count the rate accrues with.</summary>
    public DayCountConvention DayCount { get; }

    /// <summary>The code.</summary>
    public override string ToString()
        => Code;
}
