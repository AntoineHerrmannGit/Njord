using Njord.Domain.Calendars;
using static Njord.Domain.Tests.Calendars.CalendarSamples;

namespace Njord.Domain.Tests.Calendars;

public sealed class TradingSessionSetTests
{
    private static readonly TradingCalendarId _newYork = new(0);
    private static readonly TradingCalendarId _tokyo = new(1);
    private readonly TradingSessionSet _set = new([NewYork().SessionsBetween(Friday, Monday), Tokyo().SessionsBetween(Friday, Monday)]);

    [Fact]
    public void Market_is_open_from_the_opening_included_to_the_close_excluded()
    {
        Assert.Equal(2, _set.Count);
        Assert.False(_set.IsOpen(_newYork, Utc(2026, 12, 18, 14, 29)));
        Assert.True(_set.IsOpen(_newYork, Utc(2026, 12, 18, 14, 30)));
        Assert.True(_set.IsOpen(_newYork, Utc(2026, 12, 21, 20, 59)));
        Assert.False(_set.IsOpen(_newYork, Utc(2026, 12, 21, 21, 0)));
    }

    [Fact]
    public void Market_is_closed_between_sessions_and_at_the_weekend()
    {
        Assert.True(_set.IsOpen(_tokyo, Utc(2026, 12, 18, 2, 0)));
        Assert.False(_set.IsOpen(_tokyo, Utc(2026, 12, 18, 3, 0)));
        Assert.True(_set.IsOpen(_tokyo, Utc(2026, 12, 18, 3, 30)));
        Assert.False(_set.IsOpen(_newYork, Utc(2026, 12, 19, 15, 0)));
    }

    [Fact]
    public void Market_is_closed_outside_the_days_of_the_set()
    {
        Assert.False(_set.IsOpen(_newYork, Utc(2026, 12, 17, 15, 0)));
        Assert.False(_set.IsOpen(_newYork, Utc(2026, 12, 22, 15, 0)));
    }

    [Fact]
    public void Windows_of_a_calendar_are_given_back()
    {
        Assert.Equal(Tokyo().SessionsBetween(Friday, Monday), _set.WindowsOf(_tokyo));
        Assert.Throws<ArgumentException>(() => _set.WindowsOf(TradingCalendarId.Continuous));
    }

    [Fact]
    public void Continuous_instrument_is_always_open()
    {
        Assert.True(_set.IsOpen(TradingCalendarId.Continuous, Utc(2026, 12, 19, 3, 0)));
        Assert.True(TradingSessionSet.Empty.IsOpen(TradingCalendarId.Continuous, Utc(2026, 12, 19, 3, 0)));
    }

    [Fact]
    public void Overlapping_windows_are_rejected()
    {
        var first = new SessionWindow(Utc(2026, 12, 18, 14, 30), Utc(2026, 12, 18, 21, 0));
        var overlapping = new SessionWindow(Utc(2026, 12, 18, 20, 0), Utc(2026, 12, 18, 22, 0));

        Assert.Throws<ArgumentException>(() => new TradingSessionSet([[first, overlapping]]));
    }

    [Fact]
    public void Identifier_text_names_the_calendar()
    {
        Assert.Equal("calendar #1", _tokyo.ToString());
        Assert.Equal("continuous", TradingCalendarId.Continuous.ToString());
    }
}
