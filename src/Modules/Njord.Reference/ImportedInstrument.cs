using Njord.Domain.Instruments;

namespace Njord.Reference;

/// <summary>What the import did with one instrument.</summary>
/// <param name="Symbol">Its latest Njord symbol as described, or its name when the description has none.</param>
/// <param name="Instrument">Its identity in the reference; <see cref="InstrumentId.None"/> when refused.</param>
/// <param name="Outcome">What was done.</param>
/// <param name="Reason">Why it was refused, for the user; null otherwise.</param>
public sealed record ImportedInstrument(string Symbol, InstrumentId Instrument, ImportOutcome Outcome, string? Reason);
