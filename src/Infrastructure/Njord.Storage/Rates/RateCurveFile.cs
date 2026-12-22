namespace Njord.Storage.Rates;

/// <summary>A file of rate curves, such as <c>rates/EUR.ALL.ECB.json</c>, as written in JSON.</summary>
internal sealed class RateCurveFile
{
    /// <summary>When the source last answered, in UTC.</summary>
    public DateTime? CheckedAt { get; set; }

    /// <summary>The curves, by day, revisions included.</summary>
    public List<RateCurveRecord>? Curves { get; set; }
}
