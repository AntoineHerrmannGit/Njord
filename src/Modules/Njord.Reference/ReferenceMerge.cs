using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Reference;

/// <summary>
/// Merges descriptions of a provider into the reference, all at once. A description none of whose identifiers is taken
/// becomes a new instrument; one whose identifiers designate a single known instrument completes it with the schemes it
/// lacks; one whose identifiers designate several instruments is refused. Each description is judged against the
/// reference and the descriptions before it.
/// </summary>
internal sealed class ReferenceMerge
{
    private readonly List<InstrumentEntry> _entries;
    private readonly Dictionary<InstrumentId, int> _positions = [];
    private readonly Dictionary<InstrumentIdentifier, List<IdentifierMapping>> _added = [];
    private readonly ReferenceIndex _index;
    private int _nextId;

    public ReferenceMerge(ReferenceIndex index)
    {
        _index = index;
        _entries = index.Entries.ToList();
        for (var position = 0; position < _entries.Count; position++)
        {
            _positions[_entries[position].Id] = position;
        }

        _nextId = index.HighestId + 1;
    }

    /// <summary>The entries after the merge.</summary>
    public IReadOnlyList<InstrumentEntry> Entries
        => _entries;

    /// <summary>True when a description changed the reference.</summary>
    public bool HasChanged { get; private set; }

    /// <summary>Merges <paramref name="description"/>, and says what was done.</summary>
    public ImportedInstrument Add(InstrumentDescription description)
    {
        ArgumentNullException.ThrowIfNull(description);
        var symbol = LatestSymbol(description);
        var owners = OwnersOf(description);
        if (owners.Count > 1)
        {
            var designated = string.Join(", ", owners.OrderBy(owner => owner.Value));
            return new ImportedInstrument(symbol, InstrumentId.None, ImportOutcome.Refused, $"Its identifiers designate several instruments: {designated}.");
        }

        try
        {
            if (owners.Count == 0)
            {
                return Register(description, symbol);
            }

            return Complete(owners[0], description, symbol);
        }
        catch (ArgumentException exception)
        {
            return new ImportedInstrument(symbol, InstrumentId.None, ImportOutcome.Refused, exception.Message);
        }
    }

    private ImportedInstrument Register(InstrumentDescription description, string symbol)
    {
        var id = new InstrumentId(_nextId);
        var entry = new InstrumentEntry(id, description.Name, description.Identifiers.Select(identifier => ToMapping(id, identifier)).ToList());
        _nextId++;
        _positions[id] = _entries.Count;
        _entries.Add(entry);
        Remember(entry.Identifiers);
        HasChanged = true;
        return new ImportedInstrument(symbol, id, ImportOutcome.Imported, null);
    }

    private ImportedInstrument Complete(InstrumentId owner, InstrumentDescription description, string symbol)
    {
        var position = _positions[owner];
        var entry = _entries[position];
        var knownSchemes = entry.Identifiers.Select(mapping => mapping.Identifier.Scheme).ToHashSet();
        var missing = description.Identifiers
            .Where(identifier => !knownSchemes.Contains(identifier.Identifier.Scheme))
            .Select(identifier => ToMapping(owner, identifier))
            .ToList();
        if (missing.Count == 0)
        {
            return new ImportedInstrument(symbol, owner, ImportOutcome.AlreadyKnown, null);
        }

        _entries[position] = new InstrumentEntry(owner, entry.Name, [.. entry.Identifiers, .. missing]);
        Remember(missing);
        HasChanged = true;
        return new ImportedInstrument(symbol, owner, ImportOutcome.Completed, null);
    }

    /// <summary>The instruments that hold one of the identifiers of <paramref name="description"/> at one of its dates.</summary>
    private List<InstrumentId> OwnersOf(InstrumentDescription description)
    {
        var owners = new HashSet<InstrumentId>();
        foreach (var identifier in description.Identifiers)
        {
            var wanted = ToValidity(identifier);
            var mappings = _index.MappingsOf(identifier.Identifier).Concat(_added.GetValueOrDefault(identifier.Identifier) ?? []);
            foreach (var mapping in mappings)
            {
                if (mapping.Validity.Overlaps(wanted))
                {
                    owners.Add(mapping.Instrument);
                }
            }
        }

        return owners.ToList();
    }

    private void Remember(IEnumerable<IdentifierMapping> mappings)
    {
        foreach (var mapping in mappings)
        {
            if (!_added.TryGetValue(mapping.Identifier, out var known))
            {
                known = [];
                _added[mapping.Identifier] = known;
            }

            known.Add(mapping);
        }
    }

    private static string LatestSymbol(InstrumentDescription description)
    {
        var latest = description.Identifiers
            .Where(identifier => identifier.Identifier.Scheme == IdentifierScheme.Njord)
            .MaxBy(identifier => identifier.From);
        return latest?.Identifier.Value ?? description.Name;
    }

    private static IdentifierMapping ToMapping(InstrumentId id, DatedIdentifier identifier)
        => new(id, identifier.Identifier, ToValidity(identifier));

    private static ValidityPeriod ToValidity(DatedIdentifier identifier)
    {
        Timestamp? until = identifier.Until is null ? null : DayRange.StartOf(identifier.Until.Value);
        return new ValidityPeriod(DayRange.StartOf(identifier.From), until);
    }
}
