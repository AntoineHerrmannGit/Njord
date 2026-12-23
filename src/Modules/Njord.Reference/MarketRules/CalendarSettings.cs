namespace Njord.Reference.MarketRules;

/// <summary>When a market is open: the sessions of its weekdays, its holidays and its early closes, in local time.</summary>
public sealed class CalendarSettings
{
    /// <summary>The IANA time zone, such as <c>America/New_York</c>.</summary>
    public string? TimeZone { get; set; }

    /// <summary>
    /// The sessions of each day from Monday to Friday, in order: <c>09:30-16:00</c>, or <c>17:00(-1)-16:00</c> for one
    /// that opens the evening before.
    /// </summary>
    public List<string> Sessions { get; } = [];

    /// <summary>The days closed, <c>yyyy-MM-dd</c>, and why.</summary>
    public Dictionary<string, string> Holidays { get; } = new(StringComparer.Ordinal);

    /// <summary>The days that close early, <c>yyyy-MM-dd</c>, and the local time of the close, such as <c>13:00</c>.</summary>
    public Dictionary<string, string> EarlyCloses { get; } = new(StringComparer.Ordinal);
}
