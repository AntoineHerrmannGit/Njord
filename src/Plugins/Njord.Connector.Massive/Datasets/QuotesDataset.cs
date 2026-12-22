using System.Text.Json;
using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Connector.Massive.Datasets;

/// <summary>
/// Best bids and offers, <c>GET /v3/quotes/{ticker}</c>, in the order of the consolidated tape, for shares, funds, options
/// and currencies. The quotes of currencies have no size at Massive: it is zero.
/// </summary>
internal sealed class QuotesDataset : IMassiveDataset<Quote>
{
    public string Name
        => "v3/quotes";

    public string? FindUncovered(SeriesKey series)
        => null;

    public string FirstPage(string code, SeriesKey series, Timestamp from, Timestamp until)
        => TickPages.First("v3/quotes", code, from, until);

    public MassivePage<Quote> ReadPage(JsonElement page, SeriesKey series)
        => QuotePages.Read(page, series, TimeFieldOf);

    /// <summary>The quotes of currencies come from no tape: their time is the one of the bank or venue that gave them.</summary>
    private static string TimeFieldOf(JsonElement result)
        => result.TryGetProperty("sip_timestamp", out _) ? "sip_timestamp" : "participant_timestamp";
}
