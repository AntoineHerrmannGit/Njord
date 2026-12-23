using Njord.Analytics.Indicators;
using Njord.Domain.CorporateActions;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;

namespace Njord.Strategies.Indicators;

/// <summary>An indicator fed with the bars of one instrument and one length.</summary>
internal sealed class FollowedIndicator
{
    private readonly StrategyInstrument _instrument;
    private readonly BarSelection _bars;
    private Price _lastClose = Price.Undefined;

    /// <summary>Follows the bars of <paramref name="period"/>, or of the first length received when it is null.</summary>
    public FollowedIndicator(Indicator indicator, StrategyInstrument instrument, BarPeriod? period)
    {
        Indicator = indicator;
        _instrument = instrument;
        _bars = new BarSelection(instrument, period, indicator.GetType().Name);
    }

    public Indicator Indicator { get; }

    /// <summary>Gives the bar to the indicator, when it is one of its own.</summary>
    /// <exception cref="InvalidOperationException">Bars of several lengths arrive, and none was chosen.</exception>
    public void Update(in Bar bar)
    {
        if (_bars.Contains(in bar))
        {
            _lastClose = bar.Close;
            Indicator.Update(in bar);
        }
    }

    /// <summary>
    /// Restates the indicator for a change of capital of its instrument; does nothing for a dividend, as charts do.
    /// </summary>
    /// <returns>Why it could not be restated; null otherwise.</returns>
    public string? Rescale(CorporateAction action)
    {
        var hasNoHistory = !_lastClose.IsDefined;
        if (action.Instrument != _instrument.Id || !action.IsCapitalChange || hasNoHistory)
        {
            return null;
        }

        // The price of a share received in a spin-off is not known yet at the opening.
        if (!action.TryGetPriceFactor(AdjustmentPrices.FromClose(_lastClose), out var priceFactor))
        {
            return $"{Indicator.GetType().Name} on {_instrument.Symbol} mixes prices before and after this event: {action}.";
        }

        _lastClose = Price.FromDouble(_lastClose.ToDouble() * (double)priceFactor);
        Indicator.Rescale((double)priceFactor, (double)action.VolumeFactor);
        return null;
    }
}
