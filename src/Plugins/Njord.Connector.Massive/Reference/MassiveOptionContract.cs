using System.Text.Json;

namespace Njord.Connector.Massive.Reference;

/// <summary>An option as <c>v3/reference/options/contracts</c> describes it.</summary>
internal sealed record MassiveOptionContract(
    string Ticker, string UnderlyingTicker, string? UnderlyingType, string ContractType, DateOnly ExpirationDate, decimal StrikePrice)
{
    /// <summary>True for an option on an index, whose Njord root carries no country.</summary>
    public bool IsIndexOption
        => UnderlyingType == "index" || UnderlyingTicker.StartsWith("I:", StringComparison.Ordinal);

    public static MassiveOptionContract Read(JsonElement item)
    {
        var ticker = MassiveReferenceJson.RequiredText(item, "ticker");
        return new MassiveOptionContract(
            ticker,
            MassiveReferenceJson.RequiredText(item, "underlying_ticker"),
            MassiveReferenceJson.Text(item, "underlying_type"),
            MassiveReferenceJson.RequiredText(item, "contract_type"),
            MassiveReferenceJson.Day(item, "expiration_date") ?? throw new InvalidDataException($"The option {ticker} of Massive has no expiration date."),
            MassiveReferenceJson.RequiredNumber(item, "strike_price"));
    }
}
