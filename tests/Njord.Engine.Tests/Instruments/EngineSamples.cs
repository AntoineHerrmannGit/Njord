using Njord.Domain.Calendars;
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
    public static readonly DateOnly TradingDay = new(2026, 12, 18);

    public static TradingRules Rules(decimal multiplier = 1m, TradingCalendar? calendar = null)
        => new(TickTable.Constant(new TickSize(Price.FromDecimal(0.01m))), Quantity.FromDecimal(1m), multiplier, calendar);

    /// <summary>Chicago equity futures: from 17:00 the day before to 16:00 (UTC-6 in winter), closed on Christmas.</summary>
    public static TradingCalendar ChicagoFutures()
        => new(
            "CME-EQUITY",
            "America/Chicago",
            WeeklySchedule.Weekdays(DaySchedule.OneSession(new TimeOnly(17, 0), new TimeOnly(16, 0), opensPreviousDay: true)),
            [SpecialDay.Holiday(new DateOnly(2026, 12, 25), "Christmas")]);

    public static Instrument Share(int id, TradingRules? trading = null, ValidityPeriod? listing = null)
        => new(
            new InstrumentId(id), $"Share {id}", Nasdaq, Usd, QuoteConvention.Price, listing ?? Listing, trading ?? Rules(),
            new EquityTerms(EquityKind.CommonStock));

    public static Instrument ResearchShare(int id)
        => new(
            new InstrumentId(id), $"Research share {id}", Nasdaq, Usd, QuoteConvention.Price, Listing, null, new EquityTerms(
                EquityKind.CommonStock));

    public static Instrument Future(int id, DateOnly lastTradingDate, int underlying = 1, TradingCalendar? calendar = null)
        => new(
            new InstrumentId(id), $"Future {id}", new Venue("XCME"), Usd, QuoteConvention.Price, Listing, Rules(50m, calendar),
            new FutureTerms("ES", new ContractMonth(lastTradingDate.Year, lastTradingDate.Month), lastTradingDate, SettlementMethod.Cash,
                new InstrumentId(underlying)));

    public static Timestamp At(int year, int month, int day, int hour = 0, int minute = 0)
        => Timestamp.FromDateTime(new DateTime(year, month, day, hour, minute, 0, DateTimeKind.Utc));
}
