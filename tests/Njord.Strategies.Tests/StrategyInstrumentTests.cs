using Njord.Domain.Numerics;

namespace Njord.Strategies.Tests;

public sealed class StrategyInstrumentTests
{
    private readonly StrategyInstrument _apple = new FakeSession().Instruments[0];
    private readonly StrategyInstrument _untradable = new FakeSession().Instruments[1];

    [Fact]
    public void Prices_are_rounded_to_the_tick_and_quantities_down_to_the_lot()
    {
        Assert.Equal(Price.FromDecimal(10.05m), _apple.RoundDown(Price.FromDecimal(10.07m)));
        Assert.Equal(Price.FromDecimal(10.10m), _apple.RoundUp(Price.FromDecimal(10.07m)));
        Assert.Equal(Quantity.FromDecimal(20m), _apple.RoundToLots(Quantity.FromDecimal(29.9m)));
        Assert.Equal(Quantity.Zero, _apple.RoundToLots(Quantity.FromDecimal(9m)));
        Assert.Equal(Quantity.FromDecimal(-20m), _apple.RoundToLots(Quantity.FromDecimal(-29m)));
    }

    [Fact]
    public void Instrument_that_cannot_be_traded_has_no_grid()
    {
        Assert.Throws<InvalidOperationException>(() => _untradable.RoundDown(Price.Zero));
        Assert.Throws<InvalidOperationException>(() => _untradable.RoundToLots(Quantity.Zero));
        Assert.Throws<InvalidOperationException>(() => _apple.RoundUp(Price.Undefined));
    }
}
