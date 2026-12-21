using System.Text.Json;

namespace Njord.Connector.Massive.Reference;

/// <summary>A ticker as <c>v3/reference/tickers</c> describes it: a share, a fund, an index or a currency pair.</summary>
internal sealed record MassiveTickerDetails(
    string Ticker, string Name, string? Type, string? Market, string? Locale, string? CompositeFigi, DateOnly? ListDate)
{
    public static MassiveTickerDetails Read(JsonElement item)
    {
        return new MassiveTickerDetails(
            MassiveReferenceJson.RequiredText(item, "ticker"),
            MassiveReferenceJson.Text(item, "name") ?? MassiveReferenceJson.RequiredText(item, "ticker"),
            MassiveReferenceJson.Text(item, "type"),
            MassiveReferenceJson.Text(item, "market"),
            MassiveReferenceJson.Text(item, "locale"),
            MassiveReferenceJson.Text(item, "composite_figi"),
            MassiveReferenceJson.Day(item, "list_date"));
    }
}
