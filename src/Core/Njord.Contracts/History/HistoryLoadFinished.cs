using Njord.Serialization;

namespace Njord.Contracts.History;

/// <summary>A load of history is over: the last message published for it.</summary>
/// <param name="LoadId">The load, as named by <see cref="LoadHistory.LoadId"/>.</param>
/// <param name="Outcome">How it ended.</param>
/// <param name="Reason">What went wrong, for a person to read; null when it succeeded.</param>
/// <param name="FirstMissingDay">The first day that could not be had; null when it succeeded.</param>
/// <param name="LastMissingDay">The last day that could not be had; null when it succeeded.</param>
[BusMessage(BusMessageTypeIds.HistoryLoadFinished)]
public sealed partial record HistoryLoadFinished(
    Guid LoadId,
    HistoryLoadOutcome Outcome,
    string? Reason,
    DateOnly? FirstMissingDay,
    DateOnly? LastMissingDay);
