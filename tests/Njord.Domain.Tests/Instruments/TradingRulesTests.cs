using Njord.Domain.Instruments;
using Njord.Domain.Numerics;
using Njord.Domain.Tests.Calendars;

namespace Njord.Domain.Tests.Instruments;

public sealed class TradingRulesTests
{
    private static readonly TickTable _cent = TickTable.Constant(new TickSize(Price.FromDecimal(0.01m)));

    [Fact]
    public void Rules_expose_tick_table_lot_and_multiplier()
    {
        var rules = new TradingRules(_cent, Quantity.FromDecimal(100m), 50m);

        Assert.Equal(_cent, rules.TickTable);
        Assert.Equal(Quantity.FromDecimal(100m), rules.LotSize);
        Assert.Equal(50m, rules.Multiplier);
    }

    [Fact]
    public void Rules_without_calendar_trade_continuously_and_keep_a_given_calendar()
    {
        var calendar = CalendarSamples.NewYork();

        Assert.Null(new TradingRules(_cent, Quantity.FromDecimal(1m), 1m).Calendar);
        Assert.Same(calendar, new TradingRules(_cent, Quantity.FromDecimal(1m), 1m, calendar).Calendar);
    }

    [Fact]
    public void Invalid_rules_are_rejected()
    {
        Assert.Throws<ArgumentNullException>(() => new TradingRules(null!, Quantity.FromDecimal(1m), 1m));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TradingRules(_cent, Quantity.Zero, 1m));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TradingRules(_cent, Quantity.FromDecimal(1m), 0m));
    }
}
