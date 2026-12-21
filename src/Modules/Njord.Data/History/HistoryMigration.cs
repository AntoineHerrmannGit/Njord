using Njord.Domain.MarketData;

namespace Njord.Data.History;

/// <summary>
/// Copies a whole history from one store to another, e.g. to move the data folder to a larger disk (DATA-08): every
/// series, every day, every version, with its provenance, so readings as of the past give the same data afterwards.
/// The source is only read. Versions the target already holds are left out, so a copy interrupted, or overtaken by
/// days the Host stored meanwhile, is completed by running it again.
/// </summary>
public sealed class HistoryMigration
{
    private readonly IMarketDataStore _source;
    private readonly IMarketDataStore _target;

    /// <summary>Creates the copy from <paramref name="source"/> to <paramref name="target"/>.</summary>
    public HistoryMigration(IMarketDataStore source, IMarketDataStore target)
    {
        _source = source;
        _target = target;
    }

    /// <summary>
    /// Copies every series of the source, telling <paramref name="onSeriesCopied"/> of each one once copied.
    /// </summary>
    /// <returns>What the copy did, series by series.</returns>
    public async Task<IReadOnlyList<MigratedSeries>> CopyAllAsync(
        Action<MigratedSeries> onSeriesCopied,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(onSeriesCopied);
        var copied = new List<MigratedSeries>();
        var allSeries = await _source.ListSeriesAsync(cancellationToken).ConfigureAwait(false);
        foreach (var series in allSeries.OrderBy(series => series.ToString(), StringComparer.Ordinal))
        {
            var result = await CopySeriesAsync(series, cancellationToken).ConfigureAwait(false);
            copied.Add(result);
            onSeriesCopied(result);
        }

        return copied;
    }

    private Task<MigratedSeries> CopySeriesAsync(SeriesKey series, CancellationToken cancellationToken)
    {
        if (series.Type.Kind == MarketDataKind.Trades)
        {
            return CopySeriesAsync<Trade>(series, cancellationToken);
        }

        if (series.Type.Kind == MarketDataKind.Quotes)
        {
            return CopySeriesAsync<Quote>(series, cancellationToken);
        }

        return CopySeriesAsync<Bar>(series, cancellationToken);
    }

    private async Task<MigratedSeries> CopySeriesAsync<TEvent>(SeriesKey series, CancellationToken cancellationToken)
        where TEvent : struct, IMarketDataEvent
    {
        var sourceCoverage = await _source.GetCoverageAsync(series, cancellationToken).ConfigureAwait(false);
        var targetCoverage = await _target.GetCoverageAsync(series, cancellationToken).ConfigureAwait(false);
        var copied = 0;
        var present = 0;
        var conflicting = 0;
        foreach (var day in sourceCoverage.Days.Order())
        {
            var targetVersions = targetCoverage.VersionsOf(day);
            foreach (var version in sourceCoverage.VersionsOf(day))
            {
                if (targetVersions.Any(held => held.KnownSince == version.KnownSince))
                {
                    present++;
                    continue;
                }

                var targetLatest = targetCoverage.Latest(day);
                var isOlder = targetLatest is not null && targetLatest.KnownSince > version.KnownSince;
                var isIncompleteOverComplete = targetLatest is not null && targetLatest.IsComplete && !version.IsComplete;
                if (isOlder || isIncompleteOverComplete)
                {
                    conflicting++;
                    continue;
                }

                await CopyVersionAsync<TEvent>(series, version, cancellationToken).ConfigureAwait(false);
                copied++;
            }
        }

        return new MigratedSeries(series, copied, present, conflicting);
    }

    private async Task CopyVersionAsync<TEvent>(SeriesKey series, StoredDayVersion version, CancellationToken cancellationToken)
        where TEvent : struct, IMarketDataEvent
    {
        var day = await _source
            .ReadDayAsync<TEvent>(series, version.Day, version.KnownSince, cancellationToken)
            .ConfigureAwait(false);
        if (day is null)
        {
            throw new InvalidOperationException($"The source lost {series} on {version.Day} known since {version.KnownSince}.");
        }

        await _target.WriteDayAsync(day, cancellationToken).ConfigureAwait(false);
    }
}
