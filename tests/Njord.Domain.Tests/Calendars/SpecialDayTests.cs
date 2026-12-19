using Njord.Domain.Calendars;
using static Njord.Domain.Tests.Calendars.CalendarSamples;

namespace Njord.Domain.Tests.Calendars;

public sealed class SpecialDayTests
{
    [Fact]
    public void Holiday_is_a_closed_special_day()
    {
        var holiday = SpecialDay.Holiday(Christmas, "Christmas");

        Assert.False(holiday.Schedule.IsTradingDay);
        Assert.Equal("2026-12-25 Christmas: closed", holiday.ToString());
        Assert.Throws<ArgumentException>(() => SpecialDay.Holiday(Christmas, " "));
    }
}
