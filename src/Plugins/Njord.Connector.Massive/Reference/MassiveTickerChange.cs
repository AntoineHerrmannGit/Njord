using System.Text.Json;

namespace Njord.Connector.Massive.Reference;

/// <summary>A ticker taken by a company from a day on, as <c>vX/reference/tickers/{id}/events</c> tells it.</summary>
internal sealed record MassiveTickerChange(string Ticker, DateOnly Day)
{
    /// <summary>The ticker changes of the answer, oldest first.</summary>
    public static IReadOnlyList<MassiveTickerChange> ReadAll(JsonElement answer)
    {
        var events = MassiveReferenceJson.Result(answer).GetProperty("events");
        var changes = new List<MassiveTickerChange>();
        foreach (var item in events.EnumerateArray())
        {
            if (MassiveReferenceJson.Text(item, "type") != "ticker_change")
            {
                continue;
            }

            var ticker = MassiveReferenceJson.RequiredText(item.GetProperty("ticker_change"), "ticker");
            var day = MassiveReferenceJson.Day(item, "date") ?? throw new InvalidDataException("A ticker change of Massive has no date.");
            changes.Add(new MassiveTickerChange(ticker, day));
        }

        return changes.OrderBy(change => change.Day).ToList();
    }
}
