using Njord.Domain.Instruments;
using Njord.Domain.Instruments.Terms;
using Njord.Domain.Numerics;
using Njord.Domain.Time;

namespace Njord.Engine.Tests.Instruments;

/// <summary>Sample instruments for engine tests.</summary>
internal static class EngineSamples
{
    public static readonly Venue Nasdaq = new("XNAS");
    public static readonly Currency Usd = new("USD");
    public static readonly Currency Eur = new("EUR");
    public static readonly ValidityPeriod Listing = ValidityPeriod.Since(Timestamp.UnixEpoch);

    public static TradingRules Rules(decimal multiplier = 1m)
        => new(TickTable.Constant(new TickSize(Price.FromDecimal(0.01m))), Quantity.FromDecimal(1m), multiplier);

    public static Instrument Share(int id, TradingRules? trading = null, ValidityPeriod? listing = null)
        => new(
            new InstrumentId(id), $"Share {id}", Nasdaq, Usd, QuoteConvention.Price, listing ?? Listing, trading ?? Rules(),
            new EquityTerms(EquityKind.CommonStock));

    public static Instrument ResearchShare(int id)
        => new(
            new InstrumentId(id), $"Research share {id}", Nasdaq, Usd, QuoteConvention.Price, Listing, null, new EquityTerms(
                EquityKind.CommonStock));

    public static Instrument Future(int id, DateOnly lastTradingDate, int underlying = 1)
        => new(
            new InstrumentId(id), $"Future {id}", new Venue("XCME"), Usd, QuoteConvention.Price, Listing, Rules(50m),
            new FutureTerms("ES", new ContractMonth(lastTradingDate.Year, lastTradingDate.Month), lastTradingDate, SettlementMethod.Cash,
                new InstrumentId(underlying)));

    public static Timestamp At(int year, int month, int day)
        => Timestamp.FromDateTime(new DateTime(year, month, day, 0, 0, 0, DateTimeKind.Utc));
}
