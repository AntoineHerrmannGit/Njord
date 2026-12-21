namespace Njord.Reference;

/// <summary>
/// An instrument as a provider describes it, to be imported: its name and its dated identifiers, its Njord symbols
/// (scheme <c>NJORD</c>) among them, next to its code at the provider and the standard identifiers it knows.
/// </summary>
/// <param name="Name">The name, such as <c>Apple Inc.</c>.</param>
/// <param name="Identifiers">The dated identifiers.</param>
public sealed record InstrumentDescription(string Name, IReadOnlyList<DatedIdentifier> Identifiers);
