using Njord.Domain.Calendars;
using static Njord.Domain.Tests.Calendars.CalendarSamples;

namespace Njord.Domain.Tests.Calendars;

public sealed class DayScheduleTests
{
    [Fact]
    public void Sessions_must_be_in_order_without_overlap()
    {
        var morning = new TradingSession(Local(9, 0), Local(11, 30));
        var afternoon = new TradingSession(Local(12, 30), Local(15, 30));
        var overlapping = new TradingSession(Local(11, 0), Local(12, 0));

        Assert.Throws<ArgumentException>(() => new DaySchedule([afternoon, morning]));
        Assert.Throws<ArgumentException>(() => new DaySchedule([morning, overlapping]));
    }

    [Fact]
    public void Overnight_session_comes_first()
    {
        var overnight = new TradingSession(Local(17, 0), Local(8, 0), opensPreviousDay: true);
        var day = new TradingSession(Local(9, 0), Local(16, 0));

        Assert.Equal(2, new DaySchedule([overnight, day]).Sessions.Count);
        Assert.Throws<ArgumentException>(() => new DaySchedule([day, overnight]));
    }

    [Fact]
    public void Closed_day_has_no_session()
    {
        Assert.False(DaySchedule.Closed.IsTradingDay);
        Assert.Equal("closed", DaySchedule.Closed.ToString());
    }

    [Fact]
    public void Schedules_with_the_same_sessions_are_equal()
    {
        var first = DaySchedule.OneSession(Local(9, 30), Local(16, 0));
        var second = new DaySchedule([new TradingSession(Local(9, 30), Local(16, 0))]);

        Assert.Equal(first, second);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
        Assert.NotEqual(first, DaySchedule.OneSession(Local(9, 30), Local(13, 0)));
    }
}
