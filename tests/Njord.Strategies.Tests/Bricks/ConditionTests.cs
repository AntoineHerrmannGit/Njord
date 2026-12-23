using Njord.Analytics.Indicators;
using Njord.Domain.Numerics;
using Njord.Strategies.Bricks.Conditions;
using Njord.Strategies.Bricks.Measures;
using Njord.Strategies.Bricks.Sizes;

namespace Njord.Strategies.Tests.Bricks;

public sealed class ConditionTests
{
    [Fact]
    public void Crossing_is_met_once_and_touching_is_not_enough()
    {
        // The close against 10: below, equal, above, above, equal, above, below, above.
        decimal[] closes = [9m, 10m, 11m, 12m, 10m, 11m, 9m, 11m];

        Assert.Equal([2, 7], BarsWhere(new CrossesAbove(Measure.Of(BarInput.Close), 10d), closes));
        Assert.Equal([6], BarsWhere(new CrossesBelow(Measure.Of(BarInput.Close), 10d), closes));
    }

    [Fact]
    public void Crossing_is_seen_from_a_market_that_did_not_move()
        => Assert.Equal([2], BarsWhere(new CrossesAbove(Measure.Of(BarInput.Close), 10d), 10m, 10m, 11m, 12m));

    [Fact]
    public void Comparisons_are_met_at_each_bar()
    {
        Assert.Equal([1, 2], BarsWhere(new IsAbove(Measure.Of(BarInput.Close), 10d), 10m, 11m, 12m, 9m));
        Assert.Equal([3], BarsWhere(new IsBelow(Measure.Of(BarInput.Close), 10d), 10m, 11m, 12m, 9m));
    }

    [Fact]
    public void Groups_combine_their_conditions()
    {
        decimal[] closes = [1m, 5m, 9m];
        Condition IsHigh()
            => new IsAbove(Measure.Of(BarInput.Close), 3d);
        Condition IsLow()
            => new IsBelow(Measure.Of(BarInput.Close), 7d);

        Assert.Equal([1], BarsWhere(new AllOf(IsHigh(), IsLow()), closes));
        Assert.Equal([0, 1, 2], BarsWhere(new AnyOf(IsHigh(), IsLow()), closes));
        Assert.Equal([0], BarsWhere(new NoneOf(IsHigh()), closes));
        Assert.Equal("AllOf(IsAbove, NoneOf(IsBelow))", new AllOf(IsHigh(), new NoneOf(IsLow())).ToString());
        Assert.Throws<ArgumentException>(() => new AllOf());
    }

    [Fact]
    public void Crossing_in_a_group_is_followed_even_when_another_condition_fails()
    {
        // The crossing happens at bar 1, while the other condition is not met: it is over at bar 2.
        var isLate = new CustomCondition("late", bar => bar.Close.ToDouble() > 11d);

        Assert.Empty(BarsWhere(new AllOf(isLate, new CrossesAbove(Measure.Of(BarInput.Close), 10d)), 9m, 11m, 12m));
    }

    [Fact]
    public void Shared_condition_is_evaluated_once_by_bar()
    {
        var crossing = new CrossesAbove(Measure.Of(BarInput.Close), 10d);

        Assert.Equal([1], BarsWhere(new AllOf(crossing, new AnyOf(crossing)), 9m, 11m, 12m));
    }

    [Fact]
    public void Breakout_compares_with_the_bars_before()
    {
        Assert.Empty(BarsWhere(new IsAbove(Measure.Of(BarInput.Close), new Highest(2)), 1m, 2m, 3m));
        Assert.Equal([2], BarsWhere(new IsAbove(Measure.Of(BarInput.Close), Measure.Before(new Highest(2))), 1m, 2m, 3m));
    }

    [Fact]
    public void Another_result_of_an_indicator_can_be_compared()
    {
        var bands = new BollingerBands(2, 0.5);

        // Average 10 and deviation 10 at bar 1: the upper band is at 15.
        Assert.Equal([1], BarsWhere(new IsAbove(Measure.Of(BarInput.Close), Measure.Of(bands, source => source.Upper)), 0.0001m, 20m));
    }

    /// <summary>
    /// The bars, from 0, where the condition is met: the brick that reads it is updated after it.
    /// </summary>
    private static List<int> BarsWhere(Condition condition, params decimal[] closes)
    {
        var met = new List<int>();
        var bar = -1;
        var strategy = new DescribedStrategy(builder => builder
            .BuyWhen(condition)
            .ExitWhen(new CustomCondition("after", _ =>
            {
                bar++;
                if (condition.IsMet)
                {
                    met.Add(bar);
                }

                return false;
            }))
            .Trade(new FixedQuantity(Quantity.FromDecimal(1m))));
        new BrickSession(strategy).Play(closes);
        return met;
    }
}
