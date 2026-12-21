using Njord.Domain.Instruments;

namespace Njord.Reference;

/// <summary>
/// A snapshot of the reference, indexed: its entries in order, each by its identity, and the dated mappings of each
/// identifier, so that a symbol or a code is resolved without reading every entry. Never changed once built.
/// </summary>
internal sealed class ReferenceIndex
{
    private readonly Dictionary<InstrumentId, InstrumentEntry> _byId;
    private readonly Dictionary<InstrumentIdentifier, List<IdentifierMapping>> _byIdentifier;

    public ReferenceIndex(IReadOnlyList<InstrumentEntry> entries)
    {
        Entries = entries;
        _byId = new Dictionary<InstrumentId, InstrumentEntry>(entries.Count);
        _byIdentifier = [];
        foreach (var entry in entries)
        {
            _byId[entry.Id] = entry;
            foreach (var mapping in entry.Identifiers)
            {
                if (!_byIdentifier.TryGetValue(mapping.Identifier, out var mappings))
                {
                    mappings = [];
                    _byIdentifier[mapping.Identifier] = mappings;
                }

                mappings.Add(mapping);
            }
        }
    }

    /// <summary>Every entry, in the order of the store.</summary>
    public IReadOnlyList<InstrumentEntry> Entries { get; }

    /// <summary>The highest identity given so far; 0 when the reference is empty.</summary>
    public int HighestId
        => Entries.Count == 0 ? 0 : Entries.Max(entry => entry.Id.Value);

    /// <summary>The entry of <paramref name="instrument"/>; null if unknown.</summary>
    public InstrumentEntry? Find(InstrumentId instrument)
        => _byId.GetValueOrDefault(instrument);

    /// <summary>Every dated mapping of <paramref name="identifier"/>, whatever the instrument.</summary>
    public IReadOnlyList<IdentifierMapping> MappingsOf(InstrumentIdentifier identifier)
    {
        if (_byIdentifier.TryGetValue(identifier, out var mappings))
        {
            return mappings;
        }

        return [];
    }
}
