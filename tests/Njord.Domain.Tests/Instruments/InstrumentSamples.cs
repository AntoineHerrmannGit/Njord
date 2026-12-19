using Njord.Domain.Instruments;
using Njord.Domain.Instruments.Conventions;
using Njord.Domain.Instruments.Terms;
using Njord.Domain.Numerics;
using Njord.Domain.Time;

namespace Njord.Domain.Tests.Instruments;

/// <summary>Valid sample values for instrument tests.</summary>
internal static class InstrumentSamples
{
    public static readonly InstrumentId Id = new(1842);
    public static readonly InstrumentId Underlying = new(7);
    public static readonly Venue Nasdaq = new("XNAS");
    public static readonly Venue OverTheCounter = new("XOFF");
    public static readonly Currency Usd = new("USD");
    public static readonly Currency Eur = new("EUR");
    public static readonly ValidityPeriod Listing = ValidityPeriod.Since(new Timestamp(1_000));
    public static readonly TradingRules ShareRules =
        new(TickTable.Constant(new TickSize(Price.FromDecimal(0.01m))), Quantity.FromDecimal(1m), 1m);
    public static readonly RateIndex Estr = new("ESTR", Eur, Tenor.Overnight, DayCountConvention.Act360);
    public static readonly RateIndex Euribor6M = new("EURIBOR-6M", Eur, new Tenor(6, TenorUnit.Month), DayCountConvention.Act360);
    public static readonly RateIndex Sofr = new("SOFR", Usd, Tenor.Overnight, DayCountConvention.Act360);

    public static FixedLeg EurFixedLeg()
        => new(Eur, CouponFrequency.Annual, DayCountConvention.Thirty360European, BusinessDayConvention.ModifiedFollowing);

    public static FloatingLeg EuriborLeg()
        => new(
            Eur, CouponFrequency.SemiAnnual, DayCountConvention.Act360, BusinessDayConvention.ModifiedFollowing, Euribor6M, 0m,
            RateCompounding.Simple);

    public static FloatingLeg EstrLeg()
        => new(
            Eur, CouponFrequency.Quarterly, DayCountConvention.Act360, BusinessDayConvention.ModifiedFollowing, Estr, 0m,
            RateCompounding.CompoundedInArrears);

    public static FloatingLeg SofrLeg()
        => new(
            Usd, CouponFrequency.Quarterly, DayCountConvention.Act360, BusinessDayConvention.ModifiedFollowing, Sofr, 0m,
            RateCompounding.CompoundedInArrears);

    public static SwapTerms TenYearEurSwap()
        => new(new Tenor(10, TenorUnit.Year), EurFixedLeg(), EuriborLeg(), 2, NotionalExchange.None);

    public static Instrument Share(TradingRules? trading = null)
        => new(
            Id, "Apple Inc. common stock", Nasdaq, Usd, QuoteConvention.Price, Listing, trading ?? ShareRules, new EquityTerms(
                EquityKind.CommonStock));
}
