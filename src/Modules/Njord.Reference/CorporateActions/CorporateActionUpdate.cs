using Njord.Composition;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Reference.CorporateActions;

/// <summary>
/// Updates the splits and dividends of a share or a fund from a provider: adds those missing, records the corrections,
/// withdraws the announcements cancelled. The user asks for it, and a load of history does before it runs; the load
/// skips it when the source answered less than <see cref="MaximumAge"/> ago.
/// </summary>
public sealed class CorporateActionUpdate : IDisposable
{
    private const long SecondsPerDay = 86_400;

    private readonly IServiceFactory<DataSource, ICorporateActionProvider> _providers;
    private readonly ICorporateActionStore _store;
    private readonly IClock _clock;
    private readonly SemaphoreSlim _gate = new(1, 1);

    /// <summary>Creates the update over the providers registered and the store of the process.</summary>
    public CorporateActionUpdate(IServiceFactory<DataSource, ICorporateActionProvider> providers, ICorporateActionStore store, IClock clock)
    {
        _providers = providers;
        _store = store;
        _clock = clock;
    }

    /// <summary>How long an answer of a source is recent enough for a load of history: a day.</summary>
    public static TimeSpanNs MaximumAge
        => TimeSpanNs.FromSeconds(SecondsPerDay);

    /// <summary>The sources that list corporate actions.</summary>
    public IReadOnlyCollection<DataSource> Sources
        => _providers.Keys;

    /// <summary>Releases the gate of the updates.</summary>
    public void Dispose()
        => _gate.Dispose();

    /// <summary>Why <paramref name="source"/> cannot tell the actions of <paramref name="instrument"/>, for the user; null when it can.</summary>
    public string? FindObstacle(InstrumentEntry instrument, DataSource source)
    {
        ArgumentNullException.ThrowIfNull(instrument);
        var symbol = instrument.LatestSymbol;
        if (symbol.Class != NjordSymbolClass.Equity && symbol.Class != NjordSymbolClass.Etf)
        {
            return $"{symbol} is neither a share nor a fund: it has no split or dividend.";
        }

        if (!_providers.TryGet(source, out _))
        {
            return $"No provider of corporate actions for {source}.";
        }

        if (!instrument.Identifiers.Any(mapping => mapping.Identifier.Scheme == IdentifierScheme.ForSource(source)))
        {
            return $"{symbol} has no code at {source}: import it first.";
        }

        return null;
    }

    /// <summary>
    /// Updates the actions of <paramref name="instrument"/> from <paramref name="source"/>; with
    /// <paramref name="onlyIfOutdated"/>, asks nothing when the source answered less than <see cref="MaximumAge"/> ago.
    /// </summary>
    public async Task<CorporateActionUpdateReport> UpdateAsync(
        InstrumentEntry instrument, DataSource source, bool onlyIfOutdated, CancellationToken cancellationToken)
    {
        var obstacle = FindObstacle(instrument, source);
        if (obstacle is not null || !_providers.TryGet(source, out var provider))
        {
            return CorporateActionUpdateReport.Failed(obstacle ?? $"No provider of corporate actions for {source}.");
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var book = await _store.LoadAsync(instrument.Id, cancellationToken).ConfigureAwait(false);
            var now = _clock.Now;
            var lastCheck = book.LastCheckOf(source);
            if (onlyIfOutdated && lastCheck is not null && now - lastCheck.Value < MaximumAge)
            {
                return CorporateActionUpdateReport.UpToDate;
            }

            var lookup = await provider.FetchAsync(instrument, now, cancellationToken).ConfigureAwait(false);
            if (lookup.Failure is not null)
            {
                return CorporateActionUpdateReport.Failed(lookup.Failure.Message);
            }

            var merge = new CorporateActionMerge(book, source, now);
            await _store.SaveAsync(merge.Merge(lookup.Actions), cancellationToken).ConfigureAwait(false);
            return new CorporateActionUpdateReport(
                false, merge.AddedCount, merge.CorrectedCount, merge.WithdrawnCount, lookup.Warnings, null);
        }
        finally
        {
            _gate.Release();
        }
    }
}
