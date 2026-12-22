using Njord.Serialization;

namespace Njord.Contracts.Reference;

/// <summary>An import of instruments is over.</summary>
/// <param name="ImportId">The import, as named by <see cref="ImportInstruments.ImportId"/>.</param>
/// <param name="Request">What was asked, a symbol or a family.</param>
/// <param name="Outcome">How it ended.</param>
/// <param name="Reason">What went wrong, for a person to read; null when the provider answered.</param>
/// <param name="ImportedCount">Instruments new to the reference.</param>
/// <param name="CompletedCount">Instruments already known, given the codes they lacked.</param>
/// <param name="AlreadyKnownCount">Instruments already known, left as they were.</param>
/// <param name="RefusedCount">Instruments refused.</param>
/// <param name="Refused">The first instruments refused, at most <see cref="LargestRefusedCount"/>.</param>
/// <param name="Warnings">What the provider could not tell, for a person to read.</param>
[BusMessage(BusMessageTypeIds.InstrumentImportFinished)]
public sealed partial record InstrumentImportFinished(
    Guid ImportId,
    string Request,
    InstrumentImportOutcome Outcome,
    string? Reason,
    int ImportedCount,
    int CompletedCount,
    int AlreadyKnownCount,
    int RefusedCount,
    IReadOnlyList<RefusedInstrument> Refused,
    IReadOnlyList<string> Warnings)
{
    /// <summary>The most refusals told one by one; <see cref="RefusedCount"/> counts them all.</summary>
    public const int LargestRefusedCount = 100;
}
