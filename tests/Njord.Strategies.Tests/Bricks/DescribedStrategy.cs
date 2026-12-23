using Njord.Domain.MarketData;
using Njord.Domain.Numerics;
using Njord.Strategies.Bricks;

namespace Njord.Strategies.Tests.Bricks;

/// <summary>A composed strategy that a test describes; only Apple is traded unless told otherwise.</summary>
internal sealed class DescribedStrategy(Action<StrategyBuilder> describe) : ComposedStrategy
{
    public bool IsEveryInstrumentTraded { get; init; }

    public Action<DescribedStrategy>? AtStart { get; init; }

    /// <summary>What the author does itself at each bar, before the bricks.</summary>
    public Action<DescribedStrategy, Bar>? AtBar { get; init; }

    public TIndicator FollowIndex<TIndicator>(TIndicator indicator)
        where TIndicator : Njord.Analytics.Indicators.Indicator
        => Follow(indicator, BrickSession.Index);

    public void BuyMore(decimal quantity)
        => Buy(BrickSession.Apple, Quantity.FromDecimal(quantity));

    protected override void OnStarted()
        => AtStart?.Invoke(this);

    protected override void OnBar(in Bar bar)
        => AtBar?.Invoke(this, bar);

    protected override void Compose(StrategyBuilder strategy)
    {
        if (IsEveryInstrumentTraded || strategy.Instrument.Id == BrickSession.Apple)
        {
            describe(strategy);
        }
    }
}
