using Njord.Domain.CorporateActions;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using static Njord.Domain.Tests.CorporateActions.CorporateActionSamples;

namespace Njord.Domain.Tests.CorporateActions;

public sealed class DayAdjustmentTests
{
    private static readonly DayAdjustment _split = new(0.25m, 4m);
    private static readonly Timestamp _time = Timestamp.UnixEpoch;

    [Fact]
    public void Bar_keeps_its_time_and_gets_adjusted_prices_and_volume()
    {
        var bar = new Bar(Share, BarPeriod.OneMinute, _time, P(400m), P(408m), P(396m), P(404m), Q(100m));

        var adjusted = _split.ApplyTo(bar);

        Assert.Equal(new Bar(Share, BarPeriod.OneMinute, _time, P(100m), P(102m), P(99m), P(101m), Q(400m)), adjusted);
    }

    [Fact]
    public void Trade_and_quote_get_adjusted_prices_and_sizes_and_an_empty_side_stays_empty()
    {
        var trade = _split.ApplyTo(new Trade(Share, _time, _time, P(400m), Q(10m)));
        var quote = _split.ApplyTo(new Quote(Share, _time, _time, P(400m), Q(10m), Price.Undefined, Quantity.Zero));

        Assert.Equal(new Trade(Share, _time, _time, P(100m), Q(40m)), trade);
        Assert.Equal(new Quote(Share, _time, _time, P(100m), Q(40m), Price.Undefined, Quantity.Zero), quote);
    }

    [Fact]
    public void Results_are_rounded_to_the_scales_of_prices_and_quantities()
    {
        var third = new DayAdjustment(1m / 3m, 1m / 3m);

        Assert.Equal(P(0.333333333m), third.ApplyTo(P(1m)));
        Assert.Equal(Q(0.333333m), third.ApplyTo(Q(1m)));
        Assert.Equal(P(1m), DayAdjustment.None.ApplyTo(P(1m)));
    }
}
