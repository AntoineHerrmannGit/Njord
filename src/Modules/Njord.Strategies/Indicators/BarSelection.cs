using Njord.Domain.MarketData;

namespace Njord.Strategies.Indicators;

/// <summary>The bars of one instrument and one length, for a reader that must not mix lengths.</summary>
/// <param name="instrument">The instrument.</param>
/// <param name="period">The length; null for that of the first bar received.</param>
/// <param name="reader">Who reads them, for the error.</param>
internal sealed class BarSelection(StrategyInstrument instrument, BarPeriod? period, string reader)
{
    private readonly bool _isPeriodGiven = period is not null;
    private BarPeriod? _period = period;

    /// <summary>True when <paramref name="bar"/> is one of these.</summary>
    /// <exception cref="InvalidOperationException">Bars of several lengths arrive, and none was chosen.</exception>
    public bool Contains(in Bar bar)
    {
        if (bar.Instrument != instrument.Id)
        {
            return false;
        }

        _period ??= bar.Period;
        var isSelected = bar.Period == _period.Value;
        if (!isSelected && !_isPeriodGiven)
        {
            throw new InvalidOperationException(
                $"{reader} on {instrument.Symbol} receives bars of {_period} and of {bar.Period}: tell which ones to use.");
        }

        return isSelected;
    }
}
