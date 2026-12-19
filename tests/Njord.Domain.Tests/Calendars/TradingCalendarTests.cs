using Njord.Domain.Calendars;
using static Njord.Domain.Tests.Calendars.CalendarSamples;

namespace Njord.Domain.Tests.Calendars;

public sealed class TradingCalendarTests
{
    private readonly TradingCalendar _newYork = NewYork();

    [Fact]
    public void Special_day_replaces_the_usual_schedule()
    {
        Assert.Equal(DaySchedule.OneSession(Local(9, 30), Local(16, 0)), _newYork.ScheduleOn(Friday));
        Assert.Equal(DaySchedule.OneSession(Local(9, 30), Local(13, 0)), _newYork.ScheduleOn(ChristmasEve));
        Assert.False(_newYork.IsTradingDay(Christmas));
        Assert.False(_newYork.IsTradingDay(Friday.AddDays(1)));
    }

    [Fact]
    public void Next_and_previous_trading_days_skip_weekends_and_holidays()
    {
        Assert.Equal(Monday, _newYork.NextTradingDay(Friday));
        Assert.Equal(Monday.AddDays(7), _newYork.NextTradingDay(ChristmasEve));
        Assert.Equal(ChristmasEve, _newYork.PreviousTradingDay(Monday.AddDays(7)));
        Assert.Equal(ChristmasEve, _newYork.TradingDayOnOrBefore(Christmas));
        Assert.Equal(Friday, _newYork.TradingDayOnOrBefore(Friday));
    }

    [Fact]
    public void Sessions_are_converted_to_utc_with_daylight_saving_time()
    {
        var winter = _newYork.SessionsOn(Friday);
        var summer = _newYork.SessionsOn(new DateOnly(2026, 7, 1));

        Assert.Equal(new SessionWindow(Utc(2026, 12, 18, 14, 30), Utc(2026, 12, 18, 21, 0)), Assert.Single(winter));
        Assert.Equal(new SessionWindow(Utc(2026, 7, 1, 13, 30), Utc(2026, 7, 1, 20, 0)), Assert.Single(summer));
    }

    [Fact]
    public void Overnight_session_opens_the_evening_before()
    {
        var sessions = ChicagoFutures().SessionsOn(Monday);

        // Sunday 17:00 to Monday 16:00 in Chicago (UTC-6).
        Assert.Equal(new SessionWindow(Utc(2026, 12, 20, 23, 0), Utc(2026, 12, 21, 22, 0)), Assert.Single(sessions));
    }

    [Fact]
    public void Close_is_the_end_of_the_last_session()
    {
        Assert.Equal(Utc(2026, 12, 24, 18, 0), _newYork.CloseOn(ChristmasEve));
        Assert.Equal(Utc(2026, 12, 18, 6, 30), Tokyo().CloseOn(Friday));
        Assert.Null(_newYork.CloseOn(Christmas));
    }

    [Fact]
    public void Sessions_between_two_days_are_in_order_and_skip_closed_days()
    {
        var sessions = _newYork.SessionsBetween(Friday, Monday);

        Assert.Equal(
            [
                new SessionWindow(Utc(2026, 12, 18, 14, 30), Utc(2026, 12, 18, 21, 0)),
                new SessionWindow(Utc(2026, 12, 21, 14, 30), Utc(2026, 12, 21, 21, 0)),
            ],
            sessions);
    }

    [Fact]
    public void Sessions_that_touch_are_merged()
    {
        var aroundTheClock = new TradingCalendar(
            "FULL",
            "UTC",
            WeeklySchedule.Weekdays(DaySchedule.OneSession(Local(0, 0), Local(0, 0), opensPreviousDay: true)),
            []);

        var sessions = aroundTheClock.SessionsBetween(Monday, Monday.AddDays(4));

        // Sunday 00:00 to Friday 00:00, as one window.
        Assert.Equal(new SessionWindow(Utc(2026, 12, 20, 0, 0), Utc(2026, 12, 25, 0, 0)), Assert.Single(sessions));
    }

    [Fact]
    public void Open_at_checks_the_sessions_including_overnight_ones()
    {
        var chicago = ChicagoFutures();

        Assert.True(_newYork.IsOpenAt(Utc(2026, 12, 18, 14, 30)));
        Assert.False(_newYork.IsOpenAt(Utc(2026, 12, 18, 21, 0)));
        Assert.False(_newYork.IsOpenAt(Utc(2026, 12, 25, 15, 0)));
        Assert.True(chicago.IsOpenAt(Utc(2026, 12, 21, 0, 30)));
        Assert.False(chicago.IsOpenAt(Utc(2026, 12, 21, 22, 30)));
        Assert.True(chicago.IsOpenAt(Utc(2026, 12, 21, 23, 0)));
    }

    [Fact]
    public void Unknown_time_zone_and_duplicate_special_days_are_rejected()
    {
        var weekly = WeeklySchedule.Weekdays(DaySchedule.OneSession(Local(9, 30), Local(16, 0)));

        Assert.Throws<ArgumentException>(() => new TradingCalendar("XNYS", "Mars/Olympus", weekly, []));
        Assert.Throws<ArgumentException>(() => new TradingCalendar(
            "XNYS", "America/New_York", weekly, [SpecialDay.Holiday(Christmas, "Christmas"), SpecialDay.Holiday(Christmas, "Again")]));
    }

    [Fact]
    public void Calendars_with_the_same_content_are_equal()
    {
        Assert.Equal(NewYork(), _newYork);
        Assert.Equal(NewYork().GetHashCode(), _newYork.GetHashCode());
        Assert.NotEqual(Tokyo(), _newYork);
        Assert.Equal("XNYS (America/New_York)", _newYork.ToString());
    }
}
