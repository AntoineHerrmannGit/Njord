using Njord.Backtest.Replay;
using Njord.Backtest.Running;
using Njord.Domain.Currencies;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Engine.Instruments;
using Njord.Reference.CorporateActions;

namespace Njord.Backtest.Preparation;

/// <summary>
/// Prepares backtests from the local files: compiles the instruments, finds their corporate actions and expiries, and
/// checks everything before the first event. It never downloads anything.
/// </summary>
public sealed class BacktestPreparation
{
    private readonly ReplayPreparation _replays;
    private readonly ICorporateActionStore _corporateActions;

    /// <summary>Creates the service.</summary>
    public BacktestPreparation(ReplayPreparation replays, ICorporateActionStore corporateActions)
    {
        _replays = replays;
        _corporateActions = corporateActions;
    }

    /// <summary>Prepares <paramref name="definition"/>, or tells everything that prevents it.</summary>
    /// <exception cref="ArgumentException">A setting of the fills or of the commissions is out of range, or the period is not over.</exception>
    public async Task<BacktestPreparationResult> PrepareAsync(BacktestDefinition definition, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(definition);

        // One more day on each side: a session may open the evening before, and an order may wait for the next close.
        var universe = TradableUniverse.Build(definition.Instruments, definition.Days.First.AddDays(-1), definition.Days.Last.AddDays(1));
        var corporateActions = await ReadCorporateActionsAsync(definition, cancellationToken).ConfigureAwait(false);
        var checker = new DefinitionChecker(definition, universe, CurrencyTable.Iso4217);
        var problems = checker.FindProblems(corporateActions.Select(scheduled => scheduled.Action).ToList());
        if (problems.Count > 0)
        {
            return BacktestPreparationResult.Refused(problems);
        }

        var series = definition.Instruments.Select(instrument => definition.PriceSeries[instrument.Id]).Concat(definition.WatchedSeries).Distinct().ToList();
        var plan = new ReplayPlan(
            series, universe.Sessions, DayRange.StartOf(definition.Days.First), DayRange.StartOf(definition.Days.Last.AddDays(1)), definition.AsOf)
        {
            CorporateActions = corporateActions,
            Expiries = ExpiriesOf(definition, universe),
            DaysOfPartialSeries = PartialSeriesOf(definition, series),
        };
        var preparation = await _replays.PrepareAsync(plan, cancellationToken).ConfigureAwait(false);
        return preparation.Replay is null
            ? BacktestPreparationResult.Lacking(preparation.Missing)
            : BacktestPreparationResult.Ready(new PreparedBacktest(definition, universe, preparation.Replay));
    }

    /// <summary>The corporate actions of the period, as they were known at the date of knowledge.</summary>
    private async Task<List<ScheduledCorporateAction>> ReadCorporateActionsAsync(BacktestDefinition definition, CancellationToken cancellationToken)
    {
        var scheduled = new List<ScheduledCorporateAction>();
        foreach (var instrument in definition.Instruments.Where(instrument => instrument.AssetClass == AssetClass.Equity))
        {
            var book = await _corporateActions.LoadAsync(instrument.Id, cancellationToken).ConfigureAwait(false);
            foreach (var action in book.ActionsKnownAt(definition.AsOf).Where(action => definition.Days.Contains(action.ExDate)))
            {
                scheduled.Add(ScheduledCorporateAction.Of(action, instrument.Trading?.Calendar));
            }
        }

        return scheduled;
    }

    /// <summary>The days of the series whose instrument was not listed over the whole period, or expired before its end.</summary>
    private static Dictionary<SeriesKey, DayRange> PartialSeriesOf(BacktestDefinition definition, List<SeriesKey> series)
    {
        var lives = definition.Instruments.ToDictionary(instrument => instrument.Id, instrument => InstrumentLife.Within(instrument, definition.Days)!.Value);
        return series.Where(candidate => lives[candidate.Instrument] != definition.Days).ToDictionary(candidate => candidate, candidate => lives[candidate.Instrument]);
    }

    private static List<ScheduledExpiry> ExpiriesOf(BacktestDefinition definition, TradableUniverse universe)
    {
        var expiries = new List<ScheduledExpiry>();
        for (var slot = 0; slot < universe.Specs.Count; slot++)
        {
            ref readonly var spec = ref universe.Specs[slot];
            if (spec.AssetClass != AssetClass.Future && spec.AssetClass != AssetClass.Option)
            {
                continue;
            }

            var priceData = new List<MarketDataType> { definition.PriceSeries[spec.Id].Type };
            if (definition.PriceSeries.TryGetValue(spec.Underlying, out var ofUnderlying))
            {
                priceData.Add(ofUnderlying.Type);
            }

            expiries.Add(ScheduledExpiry.Of(in spec, priceData));
        }

        return expiries;
    }
}
