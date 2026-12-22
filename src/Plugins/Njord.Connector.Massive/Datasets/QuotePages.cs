using System.Text.Json;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;

namespace Njord.Connector.Massive.Datasets;

/// <summary>
/// Reading a page of quotes, whose endpoints differ by the name of the time only. Massive gives a price of zero for an
/// empty side; Njord makes it undefined, with no size.
/// </summary>
internal static class QuotePages
{
    /// <summary>The quotes of <paramref name="page"/>, whose time is in the field <paramref name="timeFieldOf"/> names.</summary>
    public static MassivePage<Quote> Read(JsonElement page, SeriesKey series, Func<JsonElement, string> timeFieldOf)
    {
        var quotes = new List<Quote>();
        foreach (var result in MassiveJson.Results(page))
        {
            var time = MassiveJson.ReadNanoseconds(result, timeFieldOf(result));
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
