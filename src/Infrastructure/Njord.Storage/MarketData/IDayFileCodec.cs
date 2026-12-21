using Njord.Data.History;
using Njord.Domain.MarketData;

namespace Njord.Storage.MarketData;

/// <summary>Writes and reads the file of a day of one type of event, in the schema of docs/05-format-market-data.md.</summary>
/// <typeparam name="TEvent">The type of event.</typeparam>
internal interface IDayFileCodec<TEvent>
    where TEvent : struct, IMarketDataEvent
{
    void Write(Stream stream, HistoryDay<TEvent> day);

    /// <exception cref="InvalidDataException">The file breaks the schema.</exception>
    HistoryDay<TEvent> Read(Stream stream, SeriesKey series, DateOnly day, bool isComplete);
}
