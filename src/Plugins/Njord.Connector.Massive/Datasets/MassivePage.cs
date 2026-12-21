using Njord.Domain.MarketData;

namespace Njord.Connector.Massive.Datasets;

/// <summary>One page of results of Massive, and the address of the next one, if any.</summary>
/// <typeparam name="TEvent">Type of the events.</typeparam>
/// <param name="Events">The events of the page, in time order.</param>
/// <param name="NextPage">The next page, or null when this is the last.</param>
internal sealed record MassivePage<TEvent>(IReadOnlyList<TEvent> Events, Uri? NextPage)
    where TEvent : struct, IMarketDataEvent;
