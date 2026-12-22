using Njord.Domain.Instruments;
using Njord.Serialization;

namespace Njord.Contracts.Reference;

/// <summary>An update of corporate actions is over, asked by a user or by a load of history.</summary>
/// <param name="UpdateId">The update, as named by <see cref="UpdateCorporateActions.UpdateId"/>, or the load of history.</param>
/// <param name="Instrument">The instrument.</param>
/// <param name="Symbol">Its latest Njord symbol.</param>
/// <param name="Outcome">How it ended.</param>
/// <param name="Reason">What went wrong, for a person to read; null when nothing did.</param>
/// <param name="AddedCount">Actions that were missing.</param>
/// <param name="CorrectedCount">Actions already known, whose terms changed.</param>
/// <param name="WithdrawnCount">Announced actions the source no longer lists.</param>
/// <param name="Warnings">Actions left out, for a person to read.</param>
[BusMessage(BusMessageTypeIds.CorporateActionsUpdated)]
public sealed partial record CorporateActionsUpdated(
    Guid UpdateId,
    InstrumentId Instrument,
    string Symbol,
    CorporateActionUpdateOutcome Outcome,
    string? Reason,
    int AddedCount,
    int CorrectedCount,
    int WithdrawnCount,
    IReadOnlyList<string> Warnings);
