using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;
using Njord.Domain.Time;

namespace Njord.Domain.Tests.MarketData;

public sealed class BarTests
{
    private static readonly InstrumentId _instrument = new(7);
    private static readonly Timestamp _nineThirty = Timestamp.FromDateTime(new DateTime(2026, 12, 21, 9, 30, 0, DateTimeKind.Utc));

    [Fact]
    public void Bar_is_known_at_the_end_of_its_period()
    {
        var bar = MinuteBar(open: 100, high: 102, low: 99, close: 101);

        Assert.Equal(_nineThirty + TimeSpanNs.FromSeconds(60), bar.End);
        Assert.Equal(Price.FromDecimal(102m), bar.High);
    }

    [Theory]
    [InlineData(100, 99, 98, 101)]
    [InlineData(100, 102, 101, 101)]
    [InlineData(103, 102, 99, 101)]
    [InlineData(100, 102, 99, 98)]
    public void Bar_with_inconsistent_prices_is_rejected(int open, int high, int low, int close)
    {
        Assert.Throws<ArgumentException>(() => MinuteBar(open, high, low, close));
    }

    [Fact]
    public void Bar_with_an_undefined_price_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => new Bar(
            _instrument, BarPeriod.OneMinute, _nineThirty,
            Price.Undefined, Price.FromDecimal(1m), Price.FromDecimal(1m), Price.FromDecimal(1m), Quantity.Zero));
    }

    [Fact]
    public void Bar_with_a_negative_volume_is_rejected()
    {
        var price = Price.FromDecimal(1m);

        Assert.Throws<ArgumentException>(() => new Bar(
            _instrument, BarPeriod.OneMinute, _nineThirty, price, price, price, price, Quantity.FromDecimal(-1m)));
    }

    [Fact]
    public void Bar_off_the_boundary_of_its_period_is_rejected()
    {
        var price = Price.FromDecimal(1m);
        var offBoundary = _nineThirty + TimeSpanNs.FromSeconds(10);

        Assert.Throws<ArgumentException>(() => new Bar(
            _instrument, BarPeriod.OneMinute, offBoundary, price, price, price, price, Quantity.Zero));
    }

    private static Bar MinuteBar(int open, int high, int low, int close)
        => new(
            _instrument,
            BarPeriod.OneMinute,
            _nineThirty,
            Price.FromDecimal(open),
            Price.FromDecimal(high),
            Price.FromDecimal(low),
            Price.FromDecimal(close),
            Quantity.FromDecimal(1_000m));
}
