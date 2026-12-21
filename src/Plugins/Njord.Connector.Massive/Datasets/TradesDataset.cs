using System.Text.Json;
using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Connector.Massive.Datasets;

/// <summary>
/// Trades, <c>GET /v3/trades/{ticker}</c>, in the order of the consolidated tape: the time of the tape
/// (<c>sip_timestamp</c>) is both the exchange and the receive time. The fractional size is used when given.
/// </summary>
internal sealed class TradesDataset : IMassiveDataset<Trade>
{
    public string Name
        => "v3/trades";

    public string? FindUncovered(SeriesKey series)
        => null;

    public string FirstPage(string code, SeriesKey series, Timestamp from, Timestamp until)
        => TickPages.First("v3/trades", code, from, until);

    public MassivePage<Trade> ReadPage(JsonElement page, SeriesKey series)
    {
        var trades = new List<Trade>();
        foreach (var result in MassiveJson.Results(page))
        {
            var time = MassiveJson.ReadNanoseconds(result, "sip_timestamp");
            var sizeField = result.TryGetProperty("decimal_size", out _) ? "decimal_size" : "size";
            trades.Add(new Trade(
                series.Instrument,
                time,
                time,
                MassiveJson.ReadPrice(result, "price"),
                MassiveJson.ReadQuantity(result, sizeField)));
        }

        return new MassivePage<Trade>(trades, MassiveJson.NextPage(page));
    }
}
