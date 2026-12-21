namespace Njord.Storage.Reference;

/// <summary>An instrument of a reference file, as written in JSON.</summary>
internal sealed class InstrumentRecord
{
    /// <summary>The technical identity, a positive integer never reused.</summary>
    public int Id { get; set; }

    /// <summary>The name, such as <c>Apple Inc.</c>.</summary>
    public string? Name { get; set; }

    /// <summary>The identifiers over time: Njord symbols, provider codes, ISIN…</summary>
    public List<IdentifierRecord>? Identifiers { get; set; }
}
