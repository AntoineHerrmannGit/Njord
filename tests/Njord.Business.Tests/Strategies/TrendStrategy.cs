using Njord.Analytics.Indicators;
using Njord.Strategies;
using Njord.Strategies.Bricks;
using Njord.Strategies.Bricks.Conditions;
using Njord.Strategies.Bricks.Distances;
using Njord.Strategies.Bricks.Sizes;
using Njord.Strategies.Parameters;

namespace Njord.Business.Tests.Strategies;

/// <summary>A strategy made of bricks only: follows a rise, and risks a small part of the portfolio.</summary>
public sealed class TrendStrategy : ComposedStrategy
{
    [Parameter(Description = "Bars of the fast average.", Minimum = 1)]
    public int Fast { get; init; } = 2;

    [Parameter(Description = "Bars of the slow average.", Minimum = 2)]
    public int Slow { get; init; } = 4;

    [Parameter(Description = "Part of the portfolio lost at the stop.", Minimum = 0.001, Maximum = 0.1)]
    public double Risk { get; init; } = 0.01;

    protected override void Compose(StrategyBuilder strategy)
        => strategy
            .BuyWhen(new CrossesAbove(new Sma(Fast), new Sma(Slow)))
            .Trade(new RiskFraction(Risk))
            .TrailingStop(new PriceFraction(0.1));
}
