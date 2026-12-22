namespace Njord.Data.Rates;

/// <summary>The rate curves used by default, read from the section <c>Njord:Data</c> of the configuration.</summary>
public sealed class RateCurveOptions
{
    /// <summary>The curve meant by each currency alone, e.g. <c>EUR.ALL.ECB</c> for <c>EUR</c>.</summary>
    public Dictionary<string, string> DefaultRateCurves { get; } = new(StringComparer.Ordinal);
}
