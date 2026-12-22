namespace Njord.Contracts.Reference;

/// <summary>An instrument an import refused.</summary>
/// <param name="Symbol">Its Njord symbol as described, or its name when it has none.</param>
/// <param name="Reason">Why, for a person to read.</param>
public sealed record RefusedInstrument(string Symbol, string Reason);
