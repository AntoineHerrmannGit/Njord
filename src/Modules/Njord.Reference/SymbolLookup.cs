namespace Njord.Reference;

/// <summary>The instrument a Njord symbol designates on a day, or why there is none, for the user.</summary>
public sealed record SymbolLookup
{
    private SymbolLookup(InstrumentEntry? entry, string? rejection)
    {
        Entry = entry;
        Rejection = rejection;
    }

    /// <summary>The instrument; null when the symbol designates none that day.</summary>
    public InstrumentEntry? Entry { get; }

    /// <summary>Why there is no instrument, and what to do about it; null when there is one.</summary>
    public string? Rejection { get; }

    /// <summary>The symbol designates <paramref name="entry"/>.</summary>
    public static SymbolLookup Found(InstrumentEntry entry)
        => new(entry, null);

    /// <summary>The symbol designates nothing, for <paramref name="reason"/>.</summary>
    public static SymbolLookup NotFound(string reason)
        => new(null, reason);
}
