using Njord.Domain.Calendars;
using static Njord.Domain.Tests.Calendars.CalendarSamples;

namespace Njord.Domain.Tests.Calendars;

public sealed class WeeklyScheduleTests
{
    private static readonly DaySchedule _open = DaySchedule.OneSession(Local(9, 30), Local(16, 0));

    [Fact]
    public void Weekdays_trade_and_the_weekend_is_closed()
    {
        var weekly = WeeklySchedule.Weekdays(_open);

        Assert.Equal(_open, weekly.On(DayOfWeek.Monday));
        Assert.Equal(_open, weekly.On(DayOfWeek.Friday));
        Assert.False(weekly.On(DayOfWeek.Saturday).IsTradingDay);
        Assert.False(weekly.On(DayOfWeek.Sunday).IsTradingDay);
    }

    [Fact]
    public void Week_has_seven_days_and_at_least_one_trading_day()
    {
        var closed = DaySchedule.Closed;

        Assert.Throws<ArgumentException>(() => new WeeklySchedule([_open, _open]));
        Assert.Throws<ArgumentException>(() => new WeeklySchedule([closed, closed, closed, closed, closed, closed, closed]));
    }

    [Fact]
    public void Weeks_with_the_same_days_are_equal()
    {
        Assert.Equal(WeeklySchedule.Weekdays(_open), WeeklySchedule.Weekdays(DaySchedule.OneSession(Local(9, 30), Local(16, 0))));
        Assert.Equal(
            WeeklySchedule.Weekdays(_open).GetHashCode(),
            WeeklySchedule.Weekdays(DaySchedule.OneSession(Local(9, 30), Local(16, 0))).GetHashCode());
    }
}
