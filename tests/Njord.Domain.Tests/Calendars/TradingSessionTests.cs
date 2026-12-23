using Njord.Domain.Calendars;
using static Njord.Domain.Tests.Calendars.CalendarSamples;

namespace Njord.Domain.Tests.Calendars;

public sealed class TradingSessionTests
{
    [Fact]
    public void Same_day_session_must_close_after_it_opens()
    {
        Assert.Throws<ArgumentException>(() => new TradingSession(Local(16, 0), Local(9, 30)));
        Assert.Throws<ArgumentException>(() => new TradingSession(Local(9, 30), Local(9, 30)));
    }

    [Fact]
    public void Overnight_session_lasts_at_most_a_day()
    {
        Assert.Throws<ArgumentException>(() => new TradingSession(Local(9, 0), Local(16, 0), opensPreviousDay: true));

        var fullDay = new TradingSession(Local(17, 0), Local(17, 0), opensPreviousDay: true);

        Assert.Equal(TimeSpan.FromDays(1), fullDay.CloseFromMidnight - fullDay.OpenFromMidnight);
    }

    [Fact]
    public void Overnight_session_opens_before_midnight_of_its_trading_day()
    {
        var session = new TradingSession(Local(17, 0), Local(16, 0), opensPreviousDay: true);

        Assert.Equal(TimeSpan.FromHours(-7), session.OpenFromMidnight);
        Assert.Equal(TimeSpan.FromHours(16), session.CloseFromMidnight);
        Assert.Equal("17:00(-1)-16:00", session.ToString());
    }

    [Fact]
    public void Same_day_session_text_shows_its_hours()
        => Assert.Equal("09:30-16:00", new TradingSession(Local(9, 30), Local(16, 0)).ToString());

    [Theory]
    [InlineData("09:30-16:00")]
    [InlineData("17:00(-1)-16:00")]
    [InlineData("17:00(-1)-17:00")]
    public void Session_is_read_as_it_is_written(string text)
    {
        Assert.True(TradingSession.TryParse(text, out var session));
        Assert.Equal(text, session.ToString());
        Assert.Equal(text.Contains("(-1)", StringComparison.Ordinal), session.OpensPreviousDay);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("9:30-16:00")]
    [InlineData("16:00-09:30")]
    [InlineData("09:00(-1)-16:00")]
    [InlineData("17:00-16:00(-1)")]
    public void Malformed_session_is_not_read(string? text)
    {
        Assert.False(TradingSession.TryParse(text, out _));
    }
}
