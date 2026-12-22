namespace Njord.Data.Adjustment;

/// <summary>The time zones of the markets, read from the section <c>Njord:Data</c> of the configuration.</summary>
public sealed class MarketTimeZoneOptions
{
    /// <summary>The IANA time zone of the market of each country of the Njord symbols, e.g. <c>America/New_York</c> for <c>US</c>.</summary>
    public Dictionary<string, string> MarketTimeZones { get; } = new(StringComparer.Ordinal);
}
