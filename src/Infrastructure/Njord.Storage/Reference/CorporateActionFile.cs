namespace Njord.Storage.Reference;

/// <summary>A file of corporate actions, such as <c>reference/corporate-actions/1842.json</c>, as written in JSON.</summary>
internal sealed class CorporateActionFile
{
    /// <summary>When each source was last asked.</summary>
    public List<CorporateActionCheckRecord>? Checks { get; set; }

    /// <summary>The actions of the instrument, corrections included.</summary>
    public List<CorporateActionRecord>? Actions { get; set; }
}
