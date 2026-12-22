using System.Text.Json;

namespace Njord.Connector.Massive.Reference;

/// <summary>An option as <c>v3/reference/options/contracts</c> describes it.</summary>
internal sealed record MassiveOptionContract(
    string Ticker, string UnderlyingTicker, string? UnderlyingType, string? Cfi, string ContractType, DateOnly ExpirationDate, decimal StrikePrice)
{
    private const int UnderlyingAssetPosition = 3;
    private const char IndexAsset = 'I';

    /// <summary>
    /// True for an option on an index, whose Njord root carries no country. Massive names the index <c>SPX</c>, as it
    /// would a share; the CFI code (ISO 10962) tells them apart by its fourth letter, <c>I</c> in <c>OCEICS</c>.
    /// </summary>
    public bool IsIndexOption
        => UnderlyingType == "index" || (Cfi is not null && Cfi.Length > UnderlyingAssetPosition && Cfi[UnderlyingAssetPosition] == IndexAsset);

    public static MassiveOptionContract Read(JsonElement item)
    {
        var ticker = MassiveReferenceJson.RequiredText(item, "ticker");
        return new MassiveOptionContract(
            ticker,
            MassiveReferenceJson.RequiredText(item, "underlying_ticker"),
            MassiveReferenceJson.Text(item, "underlying_type"),
            MassiveReferenceJson.Text(item, "cfi"),
            MassiveReferenceJson.RequiredText(item, "contract_type"),
            MassiveReferenceJson.Day(item, "expiration_date") ?? throw new InvalidDataException($"The option {ticker} of Massive has no expiration date."),
            MassiveReferenceJson.RequiredNumber(item, "strike_price"));
    }
}
