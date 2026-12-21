using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Domain.Tests.MarketData;

public sealed class BarPeriodTests
{
    [Theory]
    [InlineData(30, "30s")]
    [InlineData(60, "1m")]
    [InlineData(300, "5m")]
    [InlineData(3_600, "1h")]
    [InlineData(14_400, "4h")]
    [InlineData(86_400, "1d")]
    public void Period_is_named_in_its_largest_whole_unit(long seconds, string name)
    {
        var period = new BarPeriod(TimeSpanNs.FromSeconds(seconds));

        Assert.Equal(name, period.ToString());
    }

    [Fact]
    public void Common_periods_are_predefined()
    {
        Assert.Equal("1m", BarPeriod.OneMinute.ToString());
        Assert.Equal("1h", BarPeriod.OneHour.ToString());
        Assert.Equal("1d", BarPeriod.OneDay.ToString());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-60_000_000_000)]
    [InlineData(1_500_000_000)]
    [InlineData(7_000_000_000)]
    [InlineData(172_800_000_000_000)]
    public void Period_that_does_not_divide_a_day_in_whole_seconds_is_rejected(long nanoseconds)
    {
        Assert.Throws<ArgumentException>(() => new BarPeriod(new TimeSpanNs(nanoseconds)));
    }
}
