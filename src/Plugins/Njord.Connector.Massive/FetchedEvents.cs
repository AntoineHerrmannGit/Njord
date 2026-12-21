using Njord.Data.Sources;
using Njord.Domain.MarketData;

namespace Njord.Connector.Massive;

/// <summary>Every event of a period, read page after page; or why Massive did not give them.</summary>
/// <typeparam name="TEvent">Type of the events.</typeparam>
internal sealed class FetchedEvents<TEvent>
    where TEvent : struct, IMarketDataEvent
{
    public FetchedEvents(IReadOnlyList<TEvent> events)
    {
        Events = events;
    }

    public FetchedEvents(ProviderFailure failure)
    {
        Events = [];
        Failure = failure;
    }

    public IReadOnlyList<TEvent> Events { get; }

    public ProviderFailure? Failure { get; }
}
