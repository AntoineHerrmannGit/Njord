using System.Text.Json;
using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Connector.Massive.Datasets;

/// <summary>One endpoint of Massive for one type of event: what it covers, its first page, and how to read a page.</summary>
/// <typeparam name="TEvent">Type of the events.</typeparam>
internal interface IMassiveDataset<TEvent>
    where TEvent : struct, IMarketDataEvent
{
    /// <summary>The name of the dataset in the provenance of the days, such as <c>v3/trades</c>.</summary>
    string Name { get; }

    /// <summary>Why the endpoint cannot serve <paramref name="series"/>, or null if it can.</summary>
    string? FindUncovered(SeriesKey series);

    /// <summary>The relative address of the first page of the events of <paramref name="code"/> in [from, until).</summary>
    string FirstPage(string code, SeriesKey series, Timestamp from, Timestamp until);

    /// <summary>Reads a page of results.</summary>
    /// <exception cref="InvalidDataException">The page is not what the documentation of Massive describes.</exception>
    MassivePage<TEvent> ReadPage(JsonElement page, SeriesKey series);
}
