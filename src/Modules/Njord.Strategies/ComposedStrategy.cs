using Njord.Analytics.Indicators;
using Njord.Domain.CorporateActions;
using Njord.Domain.MarketData;
using Njord.Domain.Trading;
using Njord.Strategies.Bricks;
using Njord.Strategies.Bricks.Trading;

namespace Njord.Strategies;

/// <summary>
/// A strategy made of standard bricks (STRAT-06): when to enter and to leave, how much, with which protection. Its
/// author describes it in <see cref="Compose"/>, and the bricks send the orders.
/// </summary>
/// <remarks>
/// Every event of <see cref="Strategy"/> can still be overridden: it is told before the bricks act, for example to
/// prepare a value that a <see cref="Bricks.Conditions.CustomCondition"/> reads.
/// </remarks>
public abstract class ComposedStrategy : Strategy
{
    private readonly List<BrickTrader> _traders = [];
    private readonly HashSet<Indicator> _indicatorsOfBricks = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    /// Describes how one instrument is traded; called for each instrument of the session, once, after
    /// <see cref="Strategy.OnStarted"/>. Bricks and indicators keep the state of one instrument: create them here. An
    /// instrument for which nothing is asked is not traded.
    /// </summary>
    protected abstract void Compose(StrategyBuilder strategy);

    internal sealed override void StartBricks()
    {
        foreach (var instrument in Instruments)
        {
            var builder = new StrategyBuilder(instrument);
            Compose(builder);
            if (builder.IsEmpty)
            {
                continue;
            }

            var site = new BrickSite(instrument, Portfolio, indicator => FollowForBricks(indicator, instrument, builder.Period));
            var trader = new BrickTrader(Context, site, builder.Build(site));
            _traders.Add(trader);

            // Something may already be held, for example when a session starts again.
            trader.ReadPosition();
        }
    }

    internal sealed override void TellBricks(in Bar bar)
    {
        foreach (var trader in _traders)
        {
            trader.OnBar(in bar);
        }
    }

    internal sealed override void TellBricks(CorporateAction action)
    {
        foreach (var trader in _traders)
        {
            trader.OnCorporateAction(action);
        }
    }

    internal sealed override void TellBricks(in Order order, in OrderEvent orderEvent)
    {
        foreach (var trader in _traders)
        {
            trader.OnOrderEvent(in order, in orderEvent);
        }
    }

    internal sealed override void TellBricks(in DerivativeEvent derivativeEvent)
    {
        foreach (var trader in _traders)
        {
            trader.ReadPosition();
        }
    }

    /// <summary>
    /// Follows an indicator found in a brick. One the author already follows, maybe on another instrument, stays as it is.
    /// </summary>
    private void FollowForBricks(Indicator indicator, StrategyInstrument instrument, BarPeriod? period)
    {
        if (_indicatorsOfBricks.Contains(indicator))
        {
            throw new InvalidOperationException(
                $"The same {indicator.GetType().Name} is used for {instrument.Symbol} and for another instrument: create it in Compose.");
        }

        if (!IsFollowed(indicator))
        {
            Follow(indicator, instrument.Id, period);
            _indicatorsOfBricks.Add(indicator);
        }
    }
}
