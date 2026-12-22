using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Time;
using Njord.Reference;

namespace Njord.Host;

/// <summary>
/// Turns the symbol of a <see cref="HistoryLoadCommand"/> into the instrument it designates on its day, today unless
/// given, and keeps the days asked on which this instrument existed, whatever its symbol was then.
/// </summary>
internal sealed class HistoryLoadPlanner
{
    private readonly InstrumentReference _reference;
    private readonly IClock _clock;

    public HistoryLoadPlanner(InstrumentReference reference, IClock clock)
    {
        _reference = reference;
        _clock = clock;
    }

    /// <summary>Plans <paramref name="command"/>; returns no load, and why, when its symbol or its days designate nothing.</summary>
    public async Task<(HistoryLoad? Load, string? Rejection)> PlanAsync(HistoryLoadCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var symbolDay = command.SymbolDay ?? DayRange.DayOf(_clock.Now);
        var lookup = await _reference.LookUpAsync(command.Symbol, symbolDay, cancellationToken).ConfigureAwait(false);
        if (lookup.Entry is null)
        {
            return (null, lookup.Rejection);
        }

        var days = InstrumentPeriods.LifeWithin(lookup.Entry, command.Days, IdentifierScheme.ForSource(command.Source));
        if (days is null)
        {
            return (null, $"{command.Symbol} ({lookup.Entry.Name}) did not exist from {command.Days.First:yyyy-MM-dd} to {command.Days.Last:yyyy-MM-dd}.");
        }

        var series = new SeriesKey(lookup.Entry.Id, command.Type, command.Source);
        var symbols = InstrumentPeriods.SymbolsOver(lookup.Entry, days.Value);
        return (new HistoryLoad(command.LoadId, lookup.Entry, series, days.Value, symbols), null);
    }
}
