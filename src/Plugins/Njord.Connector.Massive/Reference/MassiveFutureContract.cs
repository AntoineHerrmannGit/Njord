using System.Text.Json;

namespace Njord.Connector.Massive.Reference;

/// <summary>A future as <c>futures/v1/contracts</c> describes it.</summary>
internal sealed record MassiveFutureContract(
    string Ticker, string ProductCode, string Name, string? Type, DateOnly? FirstTradeDate, DateOnly LastTradeDate)
{
    public static MassiveFutureContract Read(JsonElement item)
    {
        var ticker = MassiveReferenceJson.RequiredText(item, "ticker");
        return new MassiveFutureContract(
            ticker,
            MassiveReferenceJson.RequiredText(item, "product_code"),
            MassiveReferenceJson.Text(item, "name") ?? ticker,
            MassiveReferenceJson.Text(item, "type"),
            MassiveReferenceJson.Day(item, "first_trade_date"),
            MassiveReferenceJson.Day(item, "last_trade_date") ?? throw new InvalidDataException($"The future {ticker} of Massive has no last trade date."));
    }
}
