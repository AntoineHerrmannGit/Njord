using Njord.Domain.Time;

namespace Njord.Domain.Tests.Time;

public sealed class TimeSpanNsTests
{
    [Fact]
    public void Factories_convert_units_to_nanoseconds()
    {
        Assert.Equal(1_000, TimeSpanNs.FromMicroseconds(1).Nanoseconds);
        Assert.Equal(1_000_000, TimeSpanNs.FromMilliseconds(1).Nanoseconds);
        Assert.Equal(1_000_000_000, TimeSpanNs.FromSeconds(1).Nanoseconds);
        Assert.Equal(0, TimeSpanNs.Zero.Nanoseconds);
    }

    [Fact]
    public void Durations_add_subtract_and_negate()
    {
        var second = TimeSpanNs.FromSeconds(1);
        var millisecond = TimeSpanNs.FromMilliseconds(1);

        Assert.Equal(new TimeSpanNs(1_001_000_000), second + millisecond);
        Assert.Equal(new TimeSpanNs(999_000_000), second - millisecond);
        Assert.Equal(new TimeSpanNs(-1_000_000), -millisecond);
    }

    [Fact]
    public void Durations_are_ordered_by_length()
    {
        var shorter = TimeSpanNs.FromMicroseconds(1);
        var longer = TimeSpanNs.FromMilliseconds(1);

        Assert.True(shorter < longer);
        Assert.True(longer > shorter);
        Assert.True(shorter <= new TimeSpanNs(shorter.Nanoseconds));
        Assert.True(longer >= new TimeSpanNs(longer.Nanoseconds));
        Assert.True(longer.CompareTo(shorter) > 0);
    }

    [Fact]
    public void Conversion_to_time_span_truncates_to_100_nanoseconds()
    {
        Assert.Equal(TimeSpan.FromTicks(15), new TimeSpanNs(1_599).ToTimeSpan());
    }

    [Fact]
    public void Text_shows_nanoseconds()
    {
        Assert.Equal("1500ns", new TimeSpanNs(1_500).ToString());
    }
}
