using System.Text.Json;
using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Connector.Massive.Datasets;

/// <summary>Best bids and offers of futures, <c>GET /futures/v1/quotes/{ticker}</c>, with sizes in contracts.</summary>
internal sealed class FutureQuotesDataset : IMassiveDataset<Quote>
{
    public string Name
        => "futures/v1/quotes";

    public string? FindUncovered(SeriesKey series)
        => null;

    public string FirstPage(string code, SeriesKey series, Timestamp from, Timestamp until)
        => TickPages.FirstOfFuture("futures/v1/quotes", code, from, until);

    public MassivePage<Quote> ReadPage(JsonElement page, SeriesKey series)
        => QuotePages.Read(page, series, _ => "timestamp");
}
