using System.Text.Json;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;
using Njord.Domain.Time;

namespace Njord.Connector.Massive.Datasets;

/// <summary>
/// Best bids and offers, <c>GET /v3/quotes/{ticker}</c>, in the order of the consolidated tape. Massive gives a price of
/// zero for an empty side; Njord makes it undefined, with no size.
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
    {
        var quotes = new List<Quote>();
        foreach (var result in MassiveJson.Results(page))
        {
            var time = MassiveJson.ReadNanoseconds(result, "sip_timestamp");
            var bid = MassiveJson.ReadPriceOrUndefinedIfZero(result, "bid_price");
            var ask = MassiveJson.ReadPriceOrUndefinedIfZero(result, "ask_price");
            quotes.Add(new Quote(
                series.Instrument,
                time,
                time,
                bid,
                SizeOfSide(bid, result, "bid_size"),
                ask,
                SizeOfSide(ask, result, "ask_size")));
        }

        return new MassivePage<Quote>(quotes, MassiveJson.NextPage(page));
    }

    private static Quantity SizeOfSide(Price price, JsonElement result, string field)
    {
        if (!price.IsDefined)
        {
            return Quantity.Zero;
        }

        return MassiveJson.ReadQuantity(result, field);
    }
}
