using Njord.Domain.Currencies;
using Njord.Domain.Instruments;
using Njord.Domain.Numerics;
using Njord.Domain.Time;

namespace Njord.Domain.Tests.CorporateActions;

/// <summary>Sample values for corporate action tests.</summary>
internal static class CorporateActionSamples
{
    public static readonly InstrumentId Share = new(1842);
    public static readonly InstrumentId NewCompany = new(2001);
    public static readonly InstrumentId Rights = new(2002);
    public static readonly DateOnly ExDate = new(2026, 6, 15);
    public static readonly DateOnly PaymentDate = new(2026, 6, 30);
    public static readonly Timestamp Recorded = new(1_000);
    public static readonly Currency Usd = new("USD");

    public static Price P(decimal value)
        => Price.FromDecimal(value);

    public static Quantity Q(decimal value)
        => Quantity.FromDecimal(value);

    public static Money Dollars(decimal amount)
        => new(amount, Usd);
}
