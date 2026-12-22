using Njord.Composition;
using Njord.Domain.Time;

namespace Njord.Data.Rates;

/// <summary>
/// Updates the rate curves from those who publish them: adds the days missing and records the revisions. The user loads
/// a curve once; the Host then keeps the curves loaded up to date, and never downloads one nobody asked for.
/// </summary>
public sealed class RateCurveUpdate : IDisposable
{
    /// <summary>How far back an update asks again for days already recorded, to notice their revisions.</summary>
    public const int RevisionWindowInDays = 30;

    private const long SecondsPerDay = 86_400;

    private readonly IServiceFactory<RateCurveId, IRateCurveProvider> _providers;
    private readonly IRateCurveStore _store;
    private readonly IClock _clock;
    private readonly SemaphoreSlim _gate = new(1, 1);

    /// <summary>Creates the update over the providers registered and the store of the process.</summary>
    public RateCurveUpdate(IServiceFactory<RateCurveId, IRateCurveProvider> providers, IRateCurveStore store, IClock clock)
    {
        _providers = providers;
        _store = store;
        _clock = clock;
    }

    /// <summary>How long the answer of a source stays recent enough: a day.</summary>
    public static TimeSpanNs MaximumAge
        => TimeSpanNs.FromSeconds(SecondsPerDay);

    /// <summary>The curves that can be downloaded, by name.</summary>
    public IReadOnlyList<RateCurveId> Curves
        => _providers.Keys.OrderBy(curve => curve.ToString(), StringComparer.Ordinal).ToList();

    /// <summary>Releases the gate of the updates.</summary>
    public void Dispose()
        => _gate.Dispose();

    /// <summary>True when <paramref name="curve"/> was loaded once, and its source last answered over <see cref="MaximumAge"/> ago.</summary>
    public async Task<bool> IsLoadedAndOutdatedAsync(RateCurveId curve, CancellationToken cancellationToken)
    {
        var history = await _store.LoadAsync(curve, cancellationToken).ConfigureAwait(false);
        return history.LastCheck is not null && _clock.Now - history.LastCheck.Value >= MaximumAge;
    }

    /// <summary>
    /// Updates <paramref name="curve"/>: everything published the first time, then the days since the last one recorded
    /// and the <see cref="RevisionWindowInDays"/> before it. With <paramref name="wholeHistory"/>, everything is asked
    /// for again, to notice older revisions.
    /// </summary>
    public async Task<RateCurveUpdateReport> UpdateAsync(RateCurveId curve, bool wholeHistory, CancellationToken cancellationToken)
    {
        if (!_providers.TryGet(curve, out var provider))
        {
            return new RateCurveUpdateReport(curve, 0, 0, null, $"No provider of the curve {curve}.");
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var history = await _store.LoadAsync(curve, cancellationToken).ConfigureAwait(false);
            DateOnly? from = null;
            if (!wholeHistory && history.LastDay is not null)
            {
                from = history.LastDay.Value.AddDays(-RevisionWindowInDays);
            }

            var response = await provider.FetchAsync(from, cancellationToken).ConfigureAwait(false);
            if (response.Failure is not null)
            {
                return new RateCurveUpdateReport(curve, 0, 0, history.LastDay, response.Failure.Message);
            }

            var updated = history.With(response.Curves, _clock.Now);
            await _store.SaveAsync(updated, cancellationToken).ConfigureAwait(false);
            var addedCount = CountDays(updated) - CountDays(history);
            var revisedCount = updated.Versions.Count - history.Versions.Count - addedCount;
            return new RateCurveUpdateReport(curve, addedCount, revisedCount, updated.LastDay, null);
        }
        finally
        {
            _gate.Release();
        }
    }

    private static int CountDays(RateCurveHistory history)
        => history.Versions.Select(version => version.Day).Distinct().Count();
}
