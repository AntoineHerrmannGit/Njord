using Njord.Analytics.Indicators;
using Njord.Domain.CorporateActions;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Strategies.Indicators;

namespace Njord.Strategies;

/// <summary>The indicators a strategy follows: they receive each bar before the strategy does.</summary>
public abstract partial class Strategy
{
    private readonly List<FollowedIndicator> _indicators = [];

    /// <summary>
    /// Keeps <paramref name="indicator"/> up to date with the bars of <paramref name="instrument"/>, and restates it when
    /// a split or another change of capital makes the prices jump. Usually called in <see cref="OnStarted"/>.
    /// </summary>
    /// <param name="indicator">The indicator, new: it is only fed from now on.</param>
    /// <param name="instrument">The instrument it measures.</param>
    /// <param name="period">The bars it reads; needed only when the strategy sees bars of several lengths of the instrument.</param>
    /// <returns><paramref name="indicator"/>, to keep in a field.</returns>
    /// <exception cref="ArgumentException">The indicator is already followed, or the instrument is not in the session.</exception>
    protected TIndicator Follow<TIndicator>(TIndicator indicator, InstrumentId instrument, BarPeriod? period = null)
        where TIndicator : Indicator
    {
        ArgumentNullException.ThrowIfNull(indicator);
        if (IsFollowed(indicator))
        {
            throw new ArgumentException("This indicator is already followed: it would receive each bar twice.", nameof(indicator));
        }

        _indicators.Add(new FollowedIndicator(indicator, InstrumentOf(instrument), period));
        return indicator;
    }

    /// <summary>True when <paramref name="indicator"/> is already kept up to date.</summary>
    internal bool IsFollowed(Indicator indicator)
        => _indicators.Any(followed => ReferenceEquals(followed.Indicator, indicator));

    internal void UpdateIndicators(in Bar bar)
    {
        foreach (var followed in _indicators)
        {
            followed.Update(in bar);
        }
    }

    internal void RescaleIndicators(CorporateAction action)
    {
        foreach (var followed in _indicators)
        {
            var problem = followed.Rescale(action);
            if (problem is not null)
            {
                Warn(problem);
            }
        }
    }
}
