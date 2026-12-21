using Njord.Domain.MarketData;

namespace Njord.Data.Sources;

/// <summary>The events of one UTC day, as a data provider returned them, in time order.</summary>
/// <typeparam name="TEvent">Type of the events.</typeparam>
/// <param name="Day">The UTC day.</param>
/// <param name="Events">The events of the day; empty when nothing happened.</param>
public sealed record FetchedDay<TEvent>(DateOnly Day, ReadOnlyMemory<TEvent> Events)
    where TEvent : struct, IMarketDataEvent;
