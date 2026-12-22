using Njord.Serialization;

namespace Njord.Contracts.Reference;

/// <summary>
/// Command to the Host: update the splits and dividends of a share or a fund from a provider, adding those missing
/// (DATA-10). The Host acknowledges at once, then publishes <see cref="CorporateActionsUpdated"/> on the topic of
/// <see cref="ReferenceTopics.CorporateActionsUpdated"/>. Subscribe to it before sending. A load of history carries out
/// the same update before it runs, under its own identifier, unless the source answered in the last day.
/// </summary>
/// <param name="UpdateId">Chosen by the sender, to name the topic of this update; unique.</param>
/// <param name="Symbol">The Njord symbol of the instrument, e.g. <c>EQ:AAPL.US</c>.</param>
/// <param name="SymbolDay">The day on which <paramref name="Symbol"/> designates it; null for today.</param>
/// <param name="Source">The source, e.g. <c>MASSIVE</c>; null when a single one is installed.</param>
/// <param name="OnlyIfOutdated">True to ask nothing when the source answered in the last day; false to always ask.</param>
[BusMessage(BusMessageTypeIds.UpdateCorporateActions)]
public sealed partial record UpdateCorporateActions(Guid UpdateId, string Symbol, DateOnly? SymbolDay, string? Source, bool OnlyIfOutdated);
