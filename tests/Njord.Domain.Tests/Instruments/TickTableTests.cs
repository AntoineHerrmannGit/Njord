using Njord.Domain.Instruments;
using Njord.Domain.Numerics;
using static Njord.Domain.Tests.Instruments.TickTableSamples;

namespace Njord.Domain.Tests.Instruments;

public sealed class TickTableTests
{
    [Theory]
    [InlineData("0", "0.0001")]
    [InlineData("0.9999", "0.0001")]
    [InlineData("1", "0.0005")]
    [InlineData("9.999", "0.001")]
    [InlineData("10", "0.005")]
    [InlineData("250", "0.05")]
    public void Tick_is_the_one_of_the_band_containing_the_price(string price, string tick)
    {
        Assert.True(Banded().TryGetTick(P(decimal.Parse(price, System.Globalization.CultureInfo.InvariantCulture)), out var found));
        Assert.Equal(Tick(decimal.Parse(tick, System.Globalization.CultureInfo.InvariantCulture)), found);
    }

    [Fact]
    public void Constant_table_applies_at_every_price_negative_ones_included()
    {
        var cent = Cent();

        Assert.True(cent.IsConstant);
        Assert.Equal("TICK-0.01", cent.Code);
        Assert.True(cent.TryGetTick(P(-37.63m), out var tick));
        Assert.Equal(Tick(0.01m), tick);
    }

    [Fact]
    public void Banded_table_has_no_tick_below_zero_nor_for_an_undefined_price()
    {
        Assert.False(Banded().IsConstant);
        Assert.False(Banded().TryGetTick(P(-0.0001m), out _));
        Assert.False(Banded().TryGetTick(Price.Undefined, out _));
        Assert.False(Cent().TryGetTick(Price.Undefined, out _));
    }

    [Fact]
    public void Tables_with_the_same_code_and_bands_are_equal()
    {
        Assert.Equal(Banded(), Banded());
        Assert.Equal(Banded().GetHashCode(), Banded().GetHashCode());
        Assert.NotEqual(Banded(), new TickTable("OTHER", Banded().Bands));
        Assert.NotEqual(Cent(), TickTable.Constant(Tick(0.05m)));
    }

    [Fact]
    public void Invalid_tables_are_rejected()
    {
        Assert.Throws<ArgumentException>(() => new TickTable("EMPTY", []));
        Assert.Throws<ArgumentException>(() => new TickTable("NOT-AT-ZERO", [Band(1m, 0.01m)]));
        Assert.Throws<ArgumentException>(() => new TickTable("DECREASING", [Band(0m, 0.01m), Band(5m, 0.01m), Band(5m, 0.05m)]));
        Assert.Throws<ArgumentException>(() => new TickTable("OFF-GRID-BELOW", [Band(0m, 0.03m), Band(1m, 0.05m)]));
        Assert.Throws<ArgumentException>(() => new TickTable("OFF-GRID-ABOVE", [Band(0m, 0.01m), Band(1.01m, 0.05m)]));
        Assert.Throws<ArgumentException>(() => new TickTable("BAD CODE", [Band(0m, 0.01m)]));
        Assert.Throws<ArgumentException>(() => new TickBand(Price.Undefined, Tick(0.01m)));
        Assert.Throws<ArgumentException>(() => new TickBand(Price.Zero, default));
    }
}
