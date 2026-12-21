using Njord.Domain.MarketData;

namespace Njord.Data.Sources;

/// <summary>
/// The answer of a data provider to a request for a run of days: every day of the run, in order, retrieved together
/// with one provenance; or why it could not answer.
/// </summary>
/// <typeparam name="TEvent">Type of the events.</typeparam>
public sealed class ProviderResponse<TEvent>
    where TEvent : struct, IMarketDataEvent
{
    /// <summary>The days returned by the provider, retrieved together.</summary>
    public ProviderResponse(DataProvenance provenance, IReadOnlyList<FetchedDay<TEvent>> days)
    {
        ArgumentNullException.ThrowIfNull(provenance);
        ArgumentNullException.ThrowIfNull(days);
        Provenance = provenance;
        Days = days;
    }

    /// <summary>The provider could not answer.</summary>
    public ProviderResponse(ProviderFailure failure)
    {
        ArgumentNullException.ThrowIfNull(failure);
        Days = [];
        Failure = failure;
    }

    /// <summary>True when the provider returned the days.</summary>
    public bool IsSuccess
        => Failure is null;

    /// <summary>Where and when the days were retrieved; null on failure.</summary>
    public DataProvenance? Provenance { get; }

    /// <summary>The days, in order; empty on failure.</summary>
    public IReadOnlyList<FetchedDay<TEvent>> Days { get; }

    /// <summary>Why the provider could not answer; null on success.</summary>
    public ProviderFailure? Failure { get; }
}
