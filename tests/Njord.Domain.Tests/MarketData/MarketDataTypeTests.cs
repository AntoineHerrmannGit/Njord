using Njord.Domain.MarketData;

namespace Njord.Domain.Tests.MarketData;

public sealed class MarketDataTypeTests
{
    [Fact]
    public void Types_are_named_for_series_and_files()
    {
        Assert.Equal("trades", MarketDataType.Trades.ToString());
        Assert.Equal("quotes", MarketDataType.Quotes.ToString());
        Assert.Equal("bars-1m", MarketDataType.Bars(BarPeriod.OneMinute).ToString());
    }

    [Fact]
    public void Only_bars_have_a_period()
    {
        Assert.Null(MarketDataType.Trades.BarPeriod);
        Assert.Equal(BarPeriod.OneHour, MarketDataType.Bars(BarPeriod.OneHour).BarPeriod);
    }

    [Fact]
    public void Bars_of_two_periods_are_two_types()
    {
        Assert.NotEqual(MarketDataType.Bars(BarPeriod.OneMinute), MarketDataType.Bars(BarPeriod.OneHour));
        Assert.Equal(MarketDataType.Bars(BarPeriod.OneMinute), MarketDataType.Bars(BarPeriod.OneMinute));
    }
}
