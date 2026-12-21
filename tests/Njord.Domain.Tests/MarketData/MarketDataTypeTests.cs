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

    [Theory]
    [InlineData("trades")]
    [InlineData("quotes")]
    [InlineData("bars-1m")]
    [InlineData("bars-30s")]
    [InlineData("bars-4h")]
    [InlineData("bars-1d")]
    public void Name_of_a_type_reads_back_as_the_type(string name)
    {
        var isRead = MarketDataType.TryParse(name, out var type);

        Assert.True(isRead);
        Assert.Equal(name, type.ToString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Trades")]
    [InlineData("bars")]
    [InlineData("bars-")]
    [InlineData("bars-60s")]
    [InlineData("bars-7m")]
    [InlineData("bars-01m")]
    [InlineData("bars-1w")]
    [InlineData("bars-2d")]
    public void Text_that_names_no_type_is_refused(string? text)
    {
        var isRead = MarketDataType.TryParse(text, out _);

        Assert.False(isRead);
    }
}
