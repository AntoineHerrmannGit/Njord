namespace Njord.Storage.Reference;

/// <summary>When a source was last asked for the corporate actions of an instrument, as written in JSON.</summary>
internal sealed class CorporateActionCheckRecord
{
    /// <summary>The source, such as <c>MASSIVE</c>.</summary>
    public string? Source { get; set; }

    /// <summary>When it last answered, in UTC.</summary>
    public DateTime At { get; set; }
}
