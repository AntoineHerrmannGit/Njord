namespace Njord.Data.History;

/// <summary>A version of a day held by <see cref="InMemoryMarketDataStore"/>: its description, and the day itself.</summary>
/// <param name="Description">What the store tells of the version without reading it.</param>
/// <param name="Day">The <see cref="HistoryDay{TEvent}"/>, of the event type of its series.</param>
internal sealed record InMemoryDayVersion(StoredDayVersion Description, object Day);
