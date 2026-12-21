using Njord.Domain.Time;
using Njord.Storage.MarketData;

namespace Njord.Storage.Tests.MarketData;

public sealed class TimestampTextTests
{
    private static readonly Timestamp _time = Timestamp.FromDateTime(new DateTime(2026, 12, 14, 23, 5, 9, DateTimeKind.Utc)) + new TimeSpanNs(123_456_789);

    [Fact]
    public void Iso_form_keeps_the_nanoseconds()
    {
        var text = TimestampText.FormatIso(_time);

        Assert.Equal("2026-12-14T23:05:09.123456789Z", text);
        Assert.True(TimestampText.TryParseIso(text, out var parsed));
        Assert.Equal(_time, parsed);
    }

    [Fact]
    public void Compact_form_keeps_the_nanoseconds()
    {
        var text = TimestampText.FormatCompact(_time);

        Assert.Equal("20261214T230509123456789Z", text);
        Assert.True(TimestampText.TryParseCompact(text, out var parsed));
        Assert.Equal(_time, parsed);
    }

    [Theory]
    [InlineData("2026-12-14T23:05:09.123Z")]
    [InlineData("2026-12-14T23:05:09.123456789")]
    [InlineData("2026-12-14 23:05:09.123456789Z")]
    [InlineData("2026-12-14T23:05:09.12345678xZ")]
    public void Malformed_iso_text_is_not_a_time(string text)
    {
        Assert.False(TimestampText.TryParseIso(text, out _));
    }
}
