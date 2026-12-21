namespace Njord.Reference;

/// <summary>
/// The rules the whole reference follows, beyond each entry: identities are unique, and an identifier, such as a
/// symbol or a provider code, designates at most one instrument at a date.
/// </summary>
internal static class ReferenceConsistency
{
    /// <summary>What breaks the rules in <paramref name="entries"/>, for the user; null if nothing does.</summary>
    public static string? FindError(IReadOnlyList<InstrumentEntry> entries)
    {
        var duplicate = entries.GroupBy(entry => entry.Id).FirstOrDefault(group => group.Count() > 1);
        if (duplicate is not null)
        {
            return $"Two instruments of the reference have the identity {duplicate.Key}.";
        }

        var mappings = entries.SelectMany(entry => entry.Identifiers).ToList();
        foreach (var identifier in mappings.GroupBy(mapping => mapping.Identifier))
        {
            var sharing = identifier.ToList();
            for (var first = 0; first < sharing.Count; first++)
            {
                for (var second = first + 1; second < sharing.Count; second++)
                {
                    if (sharing[first].Instrument != sharing[second].Instrument && sharing[first].Validity.Overlaps(sharing[second].Validity))
                    {
                        return $"{identifier.Key} designates both {sharing[first].Instrument} and {sharing[second].Instrument} at the same date.";
                    }
                }
            }
        }

        return null;
    }
}
