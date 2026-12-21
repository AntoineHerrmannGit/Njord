using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Reference;

/// <summary>
/// An instrument in the reference: its technical identity, a name for people, and its identifiers over time, its
/// <see cref="NjordSymbol"/> among them (scheme <see cref="IdentifierScheme.Njord"/>) next to its code at each data
/// provider. Each scheme has at most one value at a date, and the instrument has had a Njord symbol at least once.
/// </summary>
public sealed record InstrumentEntry
{
    /// <summary>Creates an entry.</summary>
    /// <exception cref="ArgumentException">
    /// The identity is not assigned, the name is blank, an identifier belongs to another instrument, a scheme has two
    /// values at a date, a Njord identifier is not a Njord symbol, or there is none.
    /// </exception>
    public InstrumentEntry(InstrumentId id, string name, IReadOnlyList<IdentifierMapping> identifiers)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(identifiers);
        if (!id.IsAssigned)
        {
            throw new ArgumentException("An instrument of the reference needs an assigned identity.", nameof(id));
        }

        var error = FindError(id, identifiers);
        if (error is not null)
        {
            throw new ArgumentException(error, nameof(identifiers));
        }

        Id = id;
        Name = name;
        Identifiers = identifiers;
    }

    /// <summary>The technical identity, which never changes.</summary>
    public InstrumentId Id { get; }

    /// <summary>The name, such as <c>S&amp;P 500</c>.</summary>
    public string Name { get; }

    /// <summary>Every identifier the instrument had, has, or will have, each with its validity.</summary>
    public IReadOnlyList<IdentifierMapping> Identifiers { get; }

    /// <summary>The latest Njord symbol: the current one, or the last one if the instrument has none any more.</summary>
    public NjordSymbol LatestSymbol
    {
        get
        {
            var latest = Identifiers
                .Where(mapping => mapping.Identifier.Scheme == IdentifierScheme.Njord)
                .MaxBy(mapping => mapping.Validity.From);
            return NjordSymbol.Parse(latest!.Identifier.Value);
        }
    }

    /// <summary>The Njord symbol on <paramref name="day"/>; null if it had none.</summary>
    public NjordSymbol? SymbolOn(DateOnly day)
    {
        var value = ValueOn(IdentifierScheme.Njord, day);
        if (value is null)
        {
            return null;
        }

        return NjordSymbol.Parse(value);
    }

    /// <summary>The value of <paramref name="scheme"/> on <paramref name="day"/>, such as its code at a provider; null if none.</summary>
    public string? ValueOn(IdentifierScheme scheme, DateOnly day)
    {
        var start = DayRange.StartOf(day);
        foreach (var mapping in Identifiers)
        {
            if (mapping.Identifier.Scheme == scheme && mapping.AppliesAt(start))
            {
                return mapping.Identifier.Value;
            }
        }

        return null;
    }

    /// <summary>A copy with <paramref name="identifier"/> from <paramref name="since"/>, the value it replaces ended that day.</summary>
    /// <exception cref="ArgumentException">The scheme already has a value starting on or after <paramref name="since"/>.</exception>
    public InstrumentEntry With(InstrumentIdentifier identifier, DateOnly since)
    {
        ArgumentNullException.ThrowIfNull(identifier);
        var start = DayRange.StartOf(since);
        var identifiers = new List<IdentifierMapping>();
        foreach (var mapping in Identifiers)
        {
            if (mapping.Identifier.Scheme == identifier.Scheme && mapping.AppliesAt(start))
            {
                identifiers.Add(mapping.EndAt(start));
            }
            else
            {
                identifiers.Add(mapping);
            }
        }

        identifiers.Add(new IdentifierMapping(Id, identifier, ValidityPeriod.Since(start)));
        return new InstrumentEntry(Id, Name, identifiers);
    }

    private static string? FindError(InstrumentId id, IReadOnlyList<IdentifierMapping> identifiers)
    {
        foreach (var mapping in identifiers)
        {
            if (mapping.Instrument != id)
            {
                return $"{mapping} belongs to another instrument than {id}.";
            }

            if (mapping.Identifier.Scheme == IdentifierScheme.Njord && !NjordSymbol.TryParse(mapping.Identifier.Value, out _))
            {
                return $"'{mapping.Identifier.Value}' is not a Njord symbol.";
            }
        }

        if (!identifiers.Any(mapping => mapping.Identifier.Scheme == IdentifierScheme.Njord))
        {
            return $"{id} has no Njord symbol.";
        }

        var bySchemes = identifiers.GroupBy(mapping => mapping.Identifier.Scheme);
        foreach (var scheme in bySchemes)
        {
            var mappings = scheme.ToList();
            for (var first = 0; first < mappings.Count; first++)
            {
                for (var second = first + 1; second < mappings.Count; second++)
                {
                    if (mappings[first].Validity.Overlaps(mappings[second].Validity))
                    {
                        return $"{id} has two {scheme.Key} values at the same date: {mappings[first]} and {mappings[second]}.";
                    }
                }
            }
        }

        return null;
    }
}
