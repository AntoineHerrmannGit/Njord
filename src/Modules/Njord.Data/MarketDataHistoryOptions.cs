using Njord.Data.Sources;

namespace Njord.Data;

/// <summary>Settings of the market data history read by this module, from the section <c>Njord:Data</c> of the configuration.</summary>
public sealed class MarketDataHistoryOptions
{
    /// <summary>The code of each instrument at each source, until the instrument reference exists.</summary>
    public List<ProviderCodeOptions> ProviderCodes { get; set; } = [];
}
