using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Njord.Data.Caching;
using Njord.Data.Sources;
using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Data.History;

/// <summary>
/// The local history of market data, as the rest of Njord sees it (DATA-04). It downloads from the provider only the
/// days the store lacks, or holds as incomplete, stores them, then reads them through the optional cache. A complete
/// day is never asked for again, unless its corrections are asked for explicitly; they then make a new version, and the
/// history can be read as it was known at any past instant.
/// </summary>
public sealed class HistoricalDataService
{
    private readonly IMarketDataStore _store;
    private readonly IMarketDataCache _cache;
    private readonly IClock _clock;
    private readonly Dictionary<DataSource, IHistoricalDataProvider> _providersBySource;
    private readonly ConcurrentDictionary<SeriesKey, SemaphoreSlim> _downloadGates = new();

    /// <summary>Creates the service.</summary>
    /// <exception cref="ArgumentException">Two providers serve the same source.</exception>
    public HistoricalDataService(
        IMarketDataStore store,
        IEnumerable<IHistoricalDataProvider> providers,
        IMarketDataCache cache,
        IClock clock)
    {
        ArgumentNullException.ThrowIfNull(providers);
        _store = store;
        _cache = cache;
        _clock = clock;
        _providersBySource = [];
        foreach (var provider in providers)
        {
            if (!_providersBySource.TryAdd(provider.Source, provider))
            {
                throw new ArgumentException($"Two providers serve {provider.Source}.", nameof(providers));
            }
        }
    }

    #region Reading the history

    /// <summary>
    /// The events of <paramref name="series"/> from <paramref name="from"/> included to <paramref name="until"/>
    /// excluded, as known now. Missing and incomplete days that have started are downloaded first; days that have not
    /// started yet are left out.
    /// </summary>
    public async Task<HistoryResult<TEvent>> GetAsync<TEvent>(
        SeriesKey series,
        Timestamp from,
        Timestamp until,
        CancellationToken cancellationToken)
        where TEvent : struct, IMarketDataEvent
    {
        var days = DayRange.Covering(from, until);
        var failure = await DownloadMissingDaysAsync<TEvent>(series, days, null, cancellationToken).ConfigureAwait(false);
        if (failure is not null)
        {
            return new HistoryResult<TEvent>(failure);
        }

        var asOf = _clock.Now;
        var coverage = await _store.GetCoverageAsync(series, cancellationToken).ConfigureAwait(false);
        return new HistoryResult<TEvent>(ReadDaysAsync<TEvent>(coverage, days, from, until, asOf, cancellationToken));
    }

    /// <summary>
    /// The events of <paramref name="series"/> from <paramref name="from"/> included to <paramref name="until"/>
    /// excluded, as they were known at <paramref name="asOf"/>, e.g. to run a backtest again exactly as before.
    /// Nothing is downloaded; the reading fails when a day that had started by then was not known yet.
    /// </summary>
    public async Task<HistoryResult<TEvent>> GetAsOfAsync<TEvent>(
        SeriesKey series,
        Timestamp from,
        Timestamp until,
        Timestamp asOf,
        CancellationToken cancellationToken)
        where TEvent : struct, IMarketDataEvent
    {
        var days = DayRange.Covering(from, until);
        var coverage = await _store.GetCoverageAsync(series, cancellationToken).ConfigureAwait(false);
        var unknownDays = days.Days.Where(day => DayRange.StartOf(day) < asOf && coverage.AsOf(day, asOf) is null);
        var unknownRuns = DayRange.RunsOf(unknownDays);
        if (unknownRuns.Count > 0)
        {
            var unknown = new DayRange(unknownRuns[0].First, unknownRuns[^1].Last);
            return new HistoryResult<TEvent>(new HistoryFailure(HistoryFailureReason.NotKnownAsOf, unknown, null));
        }

        return new HistoryResult<TEvent>(ReadDaysAsync<TEvent>(coverage, days, from, until, asOf, cancellationToken));
    }

    private async IAsyncEnumerable<HistoryDay<TEvent>> ReadDaysAsync<TEvent>(
        SeriesCoverage coverage,
        DayRange days,
        Timestamp from,
        Timestamp until,
        Timestamp asOf,
        [EnumeratorCancellation] CancellationToken cancellationToken)
        where TEvent : struct, IMarketDataEvent
    {
        foreach (var day in days.Days)
        {
            var version = coverage.AsOf(day, asOf);
            if (version is null)
            {
                continue;
            }

            var stored = await ReadVersionAsync<TEvent>(coverage.Series, version, cancellationToken).ConfigureAwait(false);
            yield return stored.Within(from, until);
        }
    }

    private async Task<HistoryDay<TEvent>> ReadVersionAsync<TEvent>(
        SeriesKey series,
        StoredDayVersion version,
        CancellationToken cancellationToken)
        where TEvent : struct, IMarketDataEvent
    {
        if (version.IsComplete)
        {
            var cached = await _cache
                .FindAsync<TEvent>(series, version.Day, version.KnownSince, cancellationToken)
                .ConfigureAwait(false);
            if (cached is not null)
            {
                return cached;
            }
        }

        var stored = await _store
            .ReadDayAsync<TEvent>(series, version.Day, version.KnownSince, cancellationToken)
            .ConfigureAwait(false);
        if (stored is null)
        {
            throw new InvalidOperationException($"The store lost {series} on {version.Day} known since {version.KnownSince}.");
        }

        if (stored.IsComplete)
        {
            await _cache.KeepAsync(stored, cancellationToken).ConfigureAwait(false);
        }

        return stored;
    }

    #endregion

    #region Downloading missing days

    /// <summary>
    /// Makes the days of <paramref name="days"/> that have started readable from the store for
    /// <paramref name="series"/>, downloading the missing and incomplete ones, and tells
    /// <paramref name="onDayReady"/> of each day as soon as it can be read: first the days already stored complete,
    /// then each day downloaded, in order. Other processes then read the days from the store themselves.
    /// </summary>
    /// <returns>Null when every day that has started is ready; otherwise why the others are not.</returns>
    public Task<HistoryFailure?> LoadAsync<TEvent>(
        SeriesKey series,
        DayRange days,
        Func<ReadyDay, CancellationToken, Task> onDayReady,
        CancellationToken cancellationToken)
        where TEvent : struct, IMarketDataEvent
    {
        ArgumentNullException.ThrowIfNull(onDayReady);
        return DownloadMissingDaysAsync<TEvent>(series, days, onDayReady, cancellationToken);
    }

    private async Task<HistoryFailure?> DownloadMissingDaysAsync<TEvent>(
        SeriesKey series,
        DayRange days,
        Func<ReadyDay, CancellationToken, Task>? onDayReady,
        CancellationToken cancellationToken)
        where TEvent : struct, IMarketDataEvent
    {
        var gate = _downloadGates.GetOrAdd(series, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var now = _clock.Now;
            var coverage = await _store.GetCoverageAsync(series, cancellationToken).ConfigureAwait(false);
            var startedDays = days.Days.Where(day => DayRange.StartOf(day) < now).ToList();
            if (onDayReady is not null)
            {
                foreach (var day in startedDays.Where(day => IsStoredComplete(coverage, day)))
                {
                    var stored = coverage.Latest(day)!;
                    await onDayReady(new ReadyDay(day, stored.EventCount, true, false), cancellationToken).ConfigureAwait(false);
                }
            }

            var missingDays = startedDays.Where(day => !IsStoredComplete(coverage, day));
            var missingRuns = DayRange.RunsOf(missingDays);
            if (missingRuns.Count == 0)
            {
                return null;
            }

            if (!_providersBySource.TryGetValue(series.Source, out var provider))
            {
                var missing = new DayRange(missingRuns[0].First, missingRuns[^1].Last);
                return new HistoryFailure(HistoryFailureReason.NoProvider, missing, null);
            }

            foreach (var run in missingRuns)
            {
                var response = await provider.FetchAsync<TEvent>(series, run, cancellationToken).ConfigureAwait(false);
                if (!response.IsSuccess)
                {
                    return new HistoryFailure(HistoryFailureReason.ProviderFailed, run, response.Failure);
                }

                CheckEveryDayReturned(provider, run, response);
                foreach (var fetched in response.Days)
                {
                    var isComplete = IsSettled(fetched.Day, provider, now);
                    var day = new HistoryDay<TEvent>(series, fetched.Day, response.Provenance!, isComplete, fetched.Events);
                    await _store.WriteDayAsync(day, cancellationToken).ConfigureAwait(false);
                    if (onDayReady is not null)
                    {
                        var ready = new ReadyDay(fetched.Day, fetched.Events.Length, isComplete, true);
                        await onDayReady(ready, cancellationToken).ConfigureAwait(false);
                    }
                }
            }

            return null;
        }
        finally
        {
            gate.Release();
        }
    }

    private static bool IsStoredComplete(SeriesCoverage coverage, DateOnly day)
    {
        var latest = coverage.Latest(day);
        return latest is not null && latest.IsComplete;
    }

    private static bool IsSettled(DateOnly day, IHistoricalDataProvider provider, Timestamp now)
        => DayRange.StartOf(day.AddDays(1)) + provider.SettlingDelay <= now;

    private static void CheckEveryDayReturned<TEvent>(
        IHistoricalDataProvider provider,
        DayRange run,
        ProviderResponse<TEvent> response)
        where TEvent : struct, IMarketDataEvent
    {
        var returnedDays = response.Days.Select(fetched => fetched.Day);
        if (!returnedDays.SequenceEqual(run.Days))
        {
            throw new InvalidOperationException(
                $"Provider {provider.Source} did not return every day of {run}, in order, as its contract requires.");
        }
    }

    #endregion

    #region Recording corrections

    /// <summary>
    /// Fetches again the complete days of <paramref name="days"/> for <paramref name="series"/>, to record the
    /// corrections of their source: a day whose data changed gets a new version, the old one is kept for readings as
    /// of the past. Every call costs, so it is only done when asked for. Missing and incomplete days are left to
    /// <see cref="GetAsync{TEvent}"/>.
    /// </summary>
    public async Task<RefreshResult> RefreshAsync<TEvent>(SeriesKey series, DayRange days, CancellationToken cancellationToken)
        where TEvent : struct, IMarketDataEvent
    {
        var gate = _downloadGates.GetOrAdd(series, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var coverage = await _store.GetCoverageAsync(series, cancellationToken).ConfigureAwait(false);
            var completeRuns = DayRange.RunsOf(days.Days.Where(day => IsStoredComplete(coverage, day)));
            if (completeRuns.Count == 0)
            {
                return new RefreshResult(0, 0, null);
            }

            if (!_providersBySource.TryGetValue(series.Source, out var provider))
            {
                var stored = new DayRange(completeRuns[0].First, completeRuns[^1].Last);
                return new RefreshResult(0, 0, new HistoryFailure(HistoryFailureReason.NoProvider, stored, null));
            }

            var corrected = 0;
            var unchanged = 0;
            foreach (var run in completeRuns)
            {
                var response = await provider.FetchAsync<TEvent>(series, run, cancellationToken).ConfigureAwait(false);
                if (!response.IsSuccess)
                {
                    var failure = new HistoryFailure(HistoryFailureReason.ProviderFailed, run, response.Failure);
                    return new RefreshResult(corrected, unchanged, failure);
                }

                CheckEveryDayReturned(provider, run, response);
                foreach (var fetched in response.Days)
                {
                    var latest = await _store
                        .ReadDayAsync<TEvent>(series, fetched.Day, Timestamp.MaxValue, cancellationToken)
                        .ConfigureAwait(false);
                    if (latest is not null && HaveSameEvents(latest.Events.Span, fetched.Events.Span))
                    {
                        unchanged++;
                        continue;
                    }

                    var correction = new HistoryDay<TEvent>(series, fetched.Day, response.Provenance!, true, fetched.Events);
                    await _store.WriteDayAsync(correction, cancellationToken).ConfigureAwait(false);
                    corrected++;
                }
            }

            return new RefreshResult(corrected, unchanged, null);
        }
        finally
        {
            gate.Release();
        }
    }

    private static bool HaveSameEvents<TEvent>(ReadOnlySpan<TEvent> stored, ReadOnlySpan<TEvent> fetched)
        where TEvent : struct, IMarketDataEvent
    {
        if (stored.Length != fetched.Length)
        {
            return false;
        }

        var comparer = EqualityComparer<TEvent>.Default;
        for (var index = 0; index < stored.Length; index++)
        {
            if (!comparer.Equals(stored[index], fetched[index]))
            {
                return false;
            }
        }

        return true;
    }

    #endregion
}
