namespace Njord.Data.Sources;

/// <summary>The code of an instrument at a source, an entry of <c>Njord:Data:ProviderCodes</c>.</summary>
public sealed class ProviderCodeOptions
{
    /// <summary>The source, such as <c>MASSIVE</c>.</summary>
    public string Source { get; set; } = string.Empty;

    /// <summary>The identifier of the instrument in Njord.</summary>
    public int Instrument { get; set; }

    /// <summary>Its code at the source, such as <c>AAPL</c>.</summary>
    public string Code { get; set; } = string.Empty;
}
