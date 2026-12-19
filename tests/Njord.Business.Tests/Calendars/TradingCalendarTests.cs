using Njord.Domain.Calendars;
using Njord.Domain.Instruments;
using Njord.Domain.Instruments.Terms;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using Njord.Engine.Instruments;

namespace Njord.Business.Tests.Calendars;

/// <summary>
/// Instruments trade on the hours of their market: sessions in local time, holidays and early closes from a dated list,
/// daylight saving time handled by the time zone. The session compiles those hours in UTC for the hot path, and a
/// derivative stops trading at the close of its last trading day.
/// </summary>
public sealed class TradingCalendarTests
{
    private static readonly Currency _usd = new("USD");
    private static readonly ValidityPeriod _listing = ValidityPeriod.Since(Timestamp.UnixEpoch);
    private static readonly DateOnly _christmasEve = new(2026, 12, 24);
    private static readonly DateOnly _christmas = new(2026, 12, 25);

    private static readonly TradingCalendar _newYork = new(
        "XNYS",
        "America/New_York",
        WeeklySchedule.Weekdays(DaySchedule.OneSession(new TimeOnly(9, 30), new TimeOnly(16, 0))),
        [
            new SpecialDay(_christmasEve, DaySchedule.OneSession(new TimeOnly(9, 30), new TimeOnly(13, 0)), "Christmas Eve"),
            SpecialDay.Holiday(_christmas, "Christmas"),
        ]);

    private static readonly TradingCalendar _chicagoFutures = new(
        "CME-EQUITY",
        "America/Chicago",
        WeeklySchedule.Weekdays(DaySchedule.OneSession(new TimeOnly(17, 0), new TimeOnly(16, 0), opensPreviousDay: true)),
        [SpecialDay.Holiday(_christmas, "Christmas")]);

    private static readonly TradingCalendar _tokyo = new(
        "XTKS",
        "Asia/Tokyo",
        WeeklySchedule.Weekdays(new DaySchedule(
        [
            new TradingSession(new TimeOnly(9, 0), new TimeOnly(11, 30)),
            new TradingSession(new TimeOnly(12, 30), new TimeOnly(15, 30)),
        ])),
        []);

    [Fact]
    public void Market_closes_early_on_christmas_eve_and_stays_closed_on_christmas()
    {
        // Given a New York share, and a session covering Christmas week
        var share = Share(1, _newYork);
        var (universe, spec) = Session(share, new DateOnly(2026, 12, 21), new DateOnly(2026, 12, 31));

        // When an order arrives at 12:30 and at 13:30 New York time on Christmas Eve, and at 11:00 on Christmas
        // Then the first one finds the market open, the others find it closed
        Assert.True(universe.IsTradableAt(spec, Utc(2026, 12, 24, 17, 30)));
        Assert.False(universe.IsTradableAt(spec, Utc(2026, 12, 24, 18, 30)));
        Assert.False(universe.IsTradableAt(spec, Utc(2026, 12, 25, 16, 0)));
    }

    [Fact]
    public void Opening_follows_local_time_across_daylight_saving_time()
    {
        // Given New York opening at 09:30 local time all year round
        // When its sessions are placed in UTC in winter and in summer
        var winter = _newYork.SessionsOn(new DateOnly(2026, 12, 18));
        var summer = _newYork.SessionsOn(new DateOnly(2026, 7, 1));

        // Then the market opens at 14:30 UTC in winter and 13:30 UTC in summer
        Assert.Equal(Utc(2026, 12, 18, 14, 30), winter[0].Open);
        Assert.Equal(Utc(2026, 7, 1, 13, 30), summer[0].Open);
    }

    [Fact]
    public void Futures_week_opens_on_sunday_evening()
    {
        // Given an equity future trading from 17:00 the day before to 16:00, Chicago time
        var future = Future(2, new DateOnly(2027, 3, 19), _chicagoFutures);
        var (universe, spec) = Session(future, new DateOnly(2026, 12, 21), new DateOnly(2026, 12, 21));

        // When orders arrive on Sunday at 16:30 and 17:30 Chicago time, and on Monday at 16:30
        // Then only the Sunday evening order finds the market open: it belongs to Monday's session
        Assert.False(universe.IsTradableAt(spec, Utc(2026, 12, 20, 22, 30)));
        Assert.True(universe.IsTradableAt(spec, Utc(2026, 12, 20, 23, 30)));
        Assert.False(universe.IsTradableAt(spec, Utc(2026, 12, 21, 22, 30)));
    }

    [Fact]
    public void Future_expiring_on_a_holiday_stops_at_the_close_of_the_trading_day_before()
    {
        // Given a future whose last trading date falls on Christmas, a holiday of its market
        var future = Future(3, _christmas, _chicagoFutures);

        // When the session compiles it
        var (_, spec) = Session(future, new DateOnly(2026, 12, 21), new DateOnly(2026, 12, 31));

        // Then it trades until the close of Thursday 24th, 16:00 in Chicago (22:00 UTC)
        Assert.Equal(Utc(2026, 12, 24, 22, 0), spec.TradableUntil);
    }

    [Fact]
    public void Market_is_closed_during_the_lunch_break()
    {
        // Given a Tokyo share, with a morning and an afternoon session
        var (universe, spec) = Session(Share(4, _tokyo), new DateOnly(2026, 12, 18), new DateOnly(2026, 12, 18));

        // When orders arrive at 11:00, 12:00 and 13:00 Tokyo time (UTC+9)
        // Then the market is open in the morning, closed at lunch and open again in the afternoon
        Assert.True(universe.IsTradableAt(spec, Utc(2026, 12, 18, 2, 0)));
        Assert.False(universe.IsTradableAt(spec, Utc(2026, 12, 18, 3, 0)));
        Assert.True(universe.IsTradableAt(spec, Utc(2026, 12, 18, 4, 0)));
    }

    [Fact]
    public void Instrument_without_calendar_trades_around_the_clock()
    {
        // Given an instrument with no trading hours, e.g. a crypto-currency pair
        var (universe, spec) = Session(Share(5, null), new DateOnly(2026, 12, 18), new DateOnly(2026, 12, 18));

        // When an order arrives on Christmas Day at 03:00 UTC
        // Then the instrument can trade
        Assert.True(universe.IsTradableAt(spec, Utc(2026, 12, 25, 3, 0)));
    }

    [Fact]
    public void Shared_calendar_is_stored_once()
    {
        // Given three New York shares on the same calendar and a Chicago future
        var instruments = new[]
        {
            Share(6, _newYork), Share(7, _newYork), Share(8, _newYork), Future(9, new DateOnly(2027, 3, 19), _chicagoFutures),
        };

        // When the session builds its universe
        var universe = TradableUniverse.Build(instruments, new DateOnly(2026, 12, 18), new DateOnly(2026, 12, 18));

        // Then two calendars are compiled
        Assert.Equal(2, universe.Sessions.Count);
    }

    private static (TradableUniverse Universe, InstrumentSpec Spec) Session(Instrument instrument, DateOnly first, DateOnly last)
    {
        var universe = TradableUniverse.Build([instrument], first, last);
        Assert.True(universe.Specs.TryGetSlot(instrument.Id, out var slot));
        return (universe, universe.Specs[slot]);
    }

    private static TradingRules Rules(decimal multiplier, TradingCalendar? calendar)
        => new(TickTable.Constant(new TickSize(Price.FromDecimal(0.01m))), Quantity.FromDecimal(1m), multiplier, calendar);

    private static Instrument Share(int id, TradingCalendar? calendar)
        => new(
            new InstrumentId(id), $"Share {id}", new Venue("XNYS"), _usd, QuoteConvention.Price, _listing, Rules(1m, calendar),
            new EquityTerms(EquityKind.CommonStock));

    private static Instrument Future(int id, DateOnly lastTradingDate, TradingCalendar calendar)
        => new(
            new InstrumentId(id), $"Future {id}", new Venue("XCME"), _usd, QuoteConvention.Price, _listing, Rules(50m, calendar),
            new FutureTerms(
                "ES", new ContractMonth(lastTradingDate.Year, lastTradingDate.Month), lastTradingDate, SettlementMethod.Cash, null));

    private static Timestamp Utc(int year, int month, int day, int hour, int minute)
        => Timestamp.FromDateTime(new DateTime(year, month, day, hour, minute, 0, DateTimeKind.Utc));
}
