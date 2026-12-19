using Njord.Domain.Calendars;
using Njord.Domain.Instruments;
using Njord.Domain.Instruments.Terms;
using Njord.Domain.Numerics;
using Njord.Domain.Time;

namespace Njord.Domain.Tests.Chains;

/// <summary>Sample futures and options for chain tests; the calendar trades every weekday, without holidays.</summary>
internal static class ChainSamples
{
    public static readonly InstrumentId Underlying = new(7);
    public static readonly TradingCalendar Weekdays = new(
        "WEEKDAYS", "UTC", WeeklySchedule.Weekdays(DaySchedule.OneSession(new TimeOnly(9, 0), new TimeOnly(17, 0))), []);

    public static readonly Instrument March = Future(11, 2027, 3, 19);
    public static readonly Instrument April = Future(12, 2027, 4, 16);
    public static readonly Instrument June = Future(13, 2027, 6, 18);
    public static readonly Instrument September = Future(14, 2027, 9, 17);

    public static Instrument Future(int id, int year, int month, int lastTradingDay, string product = "ES")
        => new(
            new InstrumentId(id), $"{product} {year}-{month:00}", new Venue("XCME"), new Currency("USD"), QuoteConvention.Price,
            ValidityPeriod.Since(Timestamp.UnixEpoch), null,
            new FutureTerms(
                product, new ContractMonth(year, month), new DateOnly(year, month, lastTradingDay), SettlementMethod.Cash, Underlying));

    public static Instrument Option(int id, OptionRight right, decimal strike, DateOnly expiry, int underlying = 7)
        => new(
            new InstrumentId(id), $"Option {id}", new Venue("XCBO"), new Currency("USD"), QuoteConvention.Price,
            ValidityPeriod.Since(Timestamp.UnixEpoch), null,
            new OptionTerms(
                new InstrumentId(underlying), right, Price.FromDecimal(strike), ExerciseStyle.European, expiry, SettlementMethod.Cash));

    public static Price P(decimal value)
        => Price.FromDecimal(value);

    public static Quantity Q(decimal value)
        => Quantity.FromDecimal(value);
}
