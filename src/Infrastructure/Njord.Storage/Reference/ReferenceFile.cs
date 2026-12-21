namespace Njord.Storage.Reference;

/// <summary>A file of the reference folder, such as <c>reference/equity.json</c>, as written in JSON.</summary>
internal sealed class ReferenceFile
{
    /// <summary>The instruments of the file.</summary>
    public List<InstrumentRecord>? Instruments { get; set; }
}
