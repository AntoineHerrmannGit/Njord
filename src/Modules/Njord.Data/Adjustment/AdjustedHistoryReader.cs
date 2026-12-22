using System.Runtime.CompilerServices;
using Njord.Data.History;
using Njord.Domain.CorporateActions;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using Njord.Reference.CorporateActions;

namespace Njord.Data.Adjustment;

/// <summary>
/// Reads the history adjusted for corporate actions (DATA-10), when the user asks for it: the prices, and the volumes
/// for the changes in the number of shares, are brought to the shares of a reference day. The files always keep the data
/// as traded, which a backtest trades. The reference day is by default that of the last price read, so that this price
/// stays real and a later split does not change the result.
/// </summary>
public sealed class AdjustedHistoryReader
{
    private readonly HistoricalDataService _history;
    private readonly IMarketDataStore _store;
    private readonly ICorporateActionStore _actions;
    private readonly MarketTimeZones _timeZones;
    private readonly IClock _clock;

    /// <summary>Creates the reader over the history and the corporate actions of the process.</summary>
    internal AdjustedHistoryReader(
        HistoricalDataService history,
        IMarketDataStore store,
        ICorporateActionStore actions,
        MarketTimeZones timeZones,
        IClock clock)
    {
        _history = history;
        _store = store;
        _actions = actions;
        _timeZones = timeZones;
        _clock = clock;
    }

    /// <summary>
    /// The events of <paramref name="series"/> from <paramref name="from"/> included to <paramref name="until"/>
    /// excluded, as known now, adjusted; missing days are downloaded first, as
    /// <see cref="HistoricalDataService.GetAsync{TEvent}"/> does. Corporate actions are not: a load by the Host updates them.
    /// </summary>
    /// <param name="series">The series.</param>
    /// <param name="from">First instant, included.</param>
    /// <param name="until">End, excluded.</param>
    /// <param name="adjustment">Which actions to adjust for.</param>
    /// <param name="referenceDay">The market day whose prices stay as traded; null for that of the last price read.</param>
    /// <param name="cancellationToken">Cancels the reading.</param>
    public async Task<AdjustedHistoryResult<TEvent>> GetAsync<TEvent>(
        SeriesKey series, Timestamp from, Timestamp until, PriceAdjustment adjustment, DateOnly? referenceDay, CancellationToken cancellationToken)
        where TEvent : struct, IMarketDataEvent
    {
        CheckAdjustment(adjustment);
        var raw = await _history.GetAsync<TEvent>(series, from, until, cancellationToken).ConfigureAwait(false);
        return await AdjustAsync(raw, series, from, until, _clock.Now, adjustment, referenceDay, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// The same events as they were known at <paramref name="asOf"/>, adjusted for the actions Njord had recorded by
    /// then, so that an earlier reading can be had again exactly. Nothing is downloaded.
    /// </summary>
    /// <param name="series">The series.</param>
    /// <param name="from">First instant, included.</param>
    /// <param name="until">End, excluded.</param>
    /// <param name="asOf">The instant of the knowledge.</param>
    /// <param name="adjustment">Which actions to adjust for.</param>
    /// <param name="referenceDay">The market day whose prices stay as traded; null for that of the last price read.</param>
    /// <param name="cancellationToken">Cancels the reading.</param>
    public async Task<AdjustedHistoryResult<TEvent>> GetAsOfAsync<TEvent>(
        SeriesKey series, Timestamp from, Timestamp until, Timestamp asOf, PriceAdjustment adjustment, DateOnly? referenceDay, CancellationToken cancellationToken)
        where TEvent : struct, IMarketDataEvent
    {
        CheckAdjustment(adjustment);
        var raw = await _history.GetAsOfAsync<TEvent>(series, from, until, asOf, cancellationToken).ConfigureAwait(false);
        return await AdjustAsync(raw, series, from, until, asOf, adjustment, referenceDay, cancellationToken).ConfigureAwait(false);
    }

    private static void CheckAdjustment(PriceAdjustment adjustment)
    {
        if (adjustment == PriceAdjustment.None || !Enum.IsDefined(adjustment))
        {
            throw new ArgumentException("Say which corporate actions to adjust for, or ask for raw prices.", nameof(adjustment));
        }
    }

    private async Task<AdjustedHistoryResult<TEvent>> AdjustAsync<TEvent>(
        HistoryResult<TEvent> raw,
        SeriesKey series,
        Timestamp from,
        Timestamp until,
        Timestamp asOf,
        PriceAdjustment adjustment,
        DateOnly? referenceDay,
        CancellationToken cancellationToken)
        where TEvent : struct, IMarketDataEvent
    {
        if (!raw.IsSuccess || adjustment == PriceAdjustment.Raw)
        {
            return new AdjustedHistoryResult<TEvent>(raw.Days, raw.Failure, null, [], [], null);
        }

        var book = await _actions.LoadAsync(series.Instrument, cancellationToken).ConfigureAwait(false);
        var checkedAt = book.LastCheckOf(series.Source);
        var coverage = await _store.GetCoverageAsync(series, cancellationToken).ConfigureAwait(false);
        var prices = new LastPrices<TEvent>(_store, coverage, asOf);
        var end = until < asOf ? until : asOf;
        var last = await prices.FindBeforeAsync(end, cancellationToken).ConfigureAwait(false);
        if (last is null || last.Time < from)
        {
            return new AdjustedHistoryResult<TEvent>(raw.Days, null, null, [], [], checkedAt);
        }

        var marketDays = await _timeZones.DaysOfAsync(series.Instrument, cancellationToken).ConfigureAwait(false);
        var firstDay = marketDays.DayOf(from);
        var lastDay = marketDays.DayOf(last.Time);
        var reference = referenceDay ?? lastDay;
        var earliest = reference < firstDay ? reference : firstDay;
        var latest = reference > lastDay ? reference : lastDay;
        var actions = book.ActionsKnownAt(asOf)
            .Where(action => action.ExDate > earliest && action.ExDate <= latest && action.IsAdjustedIn(adjustment))
            .ToList();
        var closes = await ClosesBeforeAsync(actions, prices, marketDays, cancellationToken).ConfigureAwait(false);
        var schedule = PriceAdjustmentSchedule
            .Build(actions, adjustment, action => AdjustmentPrices.FromClose(closes[action]), out var skipped)
            .RelativeTo(reference);
        var days = AdjustDaysAsync(raw.Days, new EventAdjuster(schedule, marketDays), cancellationToken);
        return new AdjustedHistoryResult<TEvent>(days, null, reference, schedule.Factors, skipped, checkedAt);
    }

    /// <summary>The last price before the ex-date of each action that needs one; undefined for the others, or when the store lacks it.</summary>
    private static async Task<Dictionary<CorporateAction, Price>> ClosesBeforeAsync<TEvent>(
        IReadOnlyList<CorporateAction> actions, LastPrices<TEvent> prices, MarketDays marketDays, CancellationToken cancellationToken)
        where TEvent : struct, IMarketDataEvent
    {
        var closes = new Dictionary<CorporateAction, Price>();
        foreach (var action in actions)
        {
            var needsNoPrice = action.TryGetPriceFactor(AdjustmentPrices.FromClose(Price.Undefined), out _);
            PricedInstant? close = null;
            if (!needsNoPrice)
            {
                close = await prices.FindBeforeAsync(marketDays.StartOf(action.ExDate), cancellationToken).ConfigureAwait(false);
            }

            closes[action] = close is null ? Price.Undefined : close.Price;
        }

        return closes;
    }

    private static async IAsyncEnumerable<HistoryDay<TEvent>> AdjustDaysAsync<TEvent>(
        IAsyncEnumerable<HistoryDay<TEvent>> days, EventAdjuster adjuster, [EnumeratorCancellation] CancellationToken cancellationToken)
        where TEvent : struct, IMarketDataEvent
    {
        await foreach (var day in days.WithCancellation(cancellationToken).ConfigureAwait(false))
        {
            yield return day.WithAdjusted(adjuster.Adjust(day.Events));
        }
    }
}
