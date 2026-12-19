using Njord.Domain.Calendars;
using static Njord.Domain.Tests.Calendars.CalendarSamples;

namespace Njord.Domain.Tests.Calendars;

public sealed class SessionWindowTests
{
    [Fact]
    public void Window_contains_its_opening_but_not_its_close()
    {
        var window = new SessionWindow(Utc(2026, 12, 18, 14, 30), Utc(2026, 12, 18, 21, 0));

        Assert.True(window.Contains(Utc(2026, 12, 18, 14, 30)));
        Assert.False(window.Contains(Utc(2026, 12, 18, 21, 0)));
    }

    [Fact]
    public void Window_must_close_after_it_opens()
        => Assert.Throws<ArgumentException>(() => new SessionWindow(Utc(2026, 12, 18, 21, 0), Utc(2026, 12, 18, 21, 0)));
}
