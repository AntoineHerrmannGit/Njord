using System.Text.Json;
using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Connector.Massive.Datasets;

/// <summary>
/// Trades of futures, <c>GET /futures/v1/trades/{ticker}</c>: the time of the exchange (<c>timestamp</c>) is both the
/// exchange and the receive time, and the size is in contracts.
/// </summary>
internal sealed class FutureTradesDataset : IMassiveDataset<Trade>
{
    public string Name
        => "futures/v1/trades";

    public string? FindUncovered(SeriesKey series)
        => null;

    public string FirstPage(string code, SeriesKey series, Timestamp from, Timestamp until)
        => TickPages.FirstOfFuture("futures/v1/trades", code, from, until);

    public MassivePage<Trade> ReadPage(JsonElement page, SeriesKey series)
    {
        var trades = new List<Trade>();
        foreach (var result in MassiveJson.Results(page))
        {
            var time = MassiveJson.ReadNanoseconds(result, "timestamp");
            trades.Add(new Trade(
                series.Instrument,
                time,
                time,
                MassiveJson.ReadPrice(result, "price"),
                MassiveJson.ReadQuantity(result, "size")));
        }

        return new MassivePage<Trade>(trades, MassiveJson.NextPage(page));
    }
}
