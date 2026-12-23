namespace Njord.Reference.MarketRules;

/// <summary>
/// The rules of the markets, read from the section <c>Njord:Reference</c> of the configuration: how each family of
/// instruments is quoted and traded, and when its market is open.
/// </summary>
public sealed class MarketRuleOptions
{
    /// <summary>The rules, by a name that tells what they are about, such as <c>us-shares</c>.</summary>
    public Dictionary<string, MarketRuleSettings> MarketRules { get; } = new(StringComparer.Ordinal);

    /// <summary>The trading calendars the rules refer to, by name, such as <c>US-EQUITY</c>.</summary>
    public Dictionary<string, CalendarSettings> Calendars { get; } = new(StringComparer.Ordinal);
}
