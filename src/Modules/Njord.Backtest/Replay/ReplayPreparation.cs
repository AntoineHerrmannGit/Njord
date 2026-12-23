using Njord.Data.History;
using Njord.Domain.Calendars;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;

namespace Njord.Backtest.Replay;

/// <summary>
/// Prepares replays of the local history. It checks first that every day is there and final, so that a long backtest
/// never stops halfway for want of data; it never downloads anything.
/// </summary>
public sealed class ReplayPreparation
{
    private readonly IMarketDataStore _store;
    private readonly HistoricalDataService _history;

    /// <summary>Creates the service.</summary>
    public ReplayPreparation(IMarketDataStore store, HistoricalDataService history)
    {
        _store = store;
        _history = history;
    }

    /// <summary>Prepares the replay of <paramref name="plan"/>, or tells everything that is missing.</summary>
    public async Task<ReplayPreparationResult> PrepareAsync(ReplayPlan plan, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(plan);
        var missing = new List<MissingHistory>();
        foreach (var series in plan.Series)
        {
            var coverage = await _store.GetCoverageAsync(series, cancellationToken).ConfigureAwait(false);
            missing.AddRange(MissingFrom(coverage, plan));
        }

        if (missing.Count > 0)
        {
            return new ReplayPreparationResult(missing);
        }

        var sources = new List<ReplaySource> { CorporateActionsOf(plan), ExpiriesOf(plan) };
        for (var calendar = 0; calendar < plan.Sessions.Count; calendar++)
        {
            var id = new TradingCalendarId(calendar);
            sources.Add(new SessionReplaySource(id, plan.Sessions.WindowsOf(id), plan.From, plan.Until));
        }

        for (var position = 0; position < plan.Series.Count; position++)
        {
            sources.Add(await OpenAsync(plan, position, cancellationToken).ConfigureAwait(false));
        }

        return new ReplayPreparationResult(new MarketReplay(sources, plan.From));
    }

    private static List<MissingHistory> MissingFrom(SeriesCoverage coverage, ReplayPlan plan)
    {
        var notLoaded = new List<DateOnly>();
        var incomplete = new List<DateOnly>();
        var (from, until) = plan.PeriodOf(coverage.Series);
        foreach (var day in DayRange.Covering(from, until).Days)
        {
            var version = coverage.AsOf(day, plan.AsOf);
            if (version is null)
            {
                notLoaded.Add(day);
            }
            else if (!version.IsComplete)
            {
                incomplete.Add(day);
            }
        }

        return
        [
            .. DayRange.RunsOf(notLoaded).Select(days => new MissingHistory(coverage.Series, days, MissingHistoryReason.NotLoaded)),
            .. DayRange.RunsOf(incomplete).Select(days => new MissingHistory(coverage.Series, days, MissingHistoryReason.Incomplete)),
        ];
    }

    private static ScheduledReplaySource<ScheduledCorporateAction> CorporateActionsOf(ReplayPlan plan)
        => new(
            plan.CorporateActions.Where(scheduled => scheduled.EffectiveAt >= plan.From && scheduled.EffectiveAt < plan.Until),
            ReplayRank.CorporateAction,
            scheduled => scheduled.EffectiveAt,
            (scheduled, handler) => handler.OnCorporateAction(scheduled.Action));

    /// <summary>Like a bar, an expiry at the very end of the period belongs to it. Options go before the futures they deliver.</summary>
    private static ScheduledReplaySource<ScheduledExpiry> ExpiriesOf(ReplayPlan plan)
        => new(
            plan.Expiries
                .Where(scheduled => scheduled.EffectiveAt > plan.From && scheduled.EffectiveAt <= plan.Until)
                .OrderBy(scheduled => scheduled.AssetClass == AssetClass.Option ? 0 : 1),
            ReplayRank.Expiry,
            scheduled => scheduled.EffectiveAt,
            (scheduled, handler) => handler.OnExpiry(scheduled.Instrument));

    private async Task<ReplaySource> OpenAsync(ReplayPlan plan, int position, CancellationToken cancellationToken)
    {
        var series = plan.Series[position];
        return series.Type.Kind switch
        {
            MarketDataKind.Bars => new BarReplaySource(await ReadAsync<Bar>(plan, series, cancellationToken).ConfigureAwait(false), position),
            MarketDataKind.Quotes => new QuoteReplaySource(await ReadAsync<Quote>(plan, series, cancellationToken).ConfigureAwait(false), position),
            MarketDataKind.Trades => new TradeReplaySource(await ReadAsync<Trade>(plan, series, cancellationToken).ConfigureAwait(false), position),
            _ => throw new InvalidOperationException($"{series} holds data that cannot be replayed."),
        };
    }

    private async Task<IAsyncEnumerable<HistoryDay<TEvent>>> ReadAsync<TEvent>(ReplayPlan plan, SeriesKey series, CancellationToken cancellationToken)
        where TEvent : struct, IMarketDataEvent
    {
        var (from, until) = plan.PeriodOf(series);
        var result = await _history.GetAsOfAsync<TEvent>(series, from, until, plan.AsOf, cancellationToken).ConfigureAwait(false);
        if (!result.IsSuccess)
        {
            throw new InvalidOperationException($"{series} was complete, and can no longer be read: {result.Failure}.");
        }

        return result.Days;
    }
}
