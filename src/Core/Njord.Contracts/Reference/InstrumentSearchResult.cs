using Njord.Serialization;

namespace Njord.Contracts.Reference;

/// <summary>The answer to <see cref="SearchInstruments"/>.</summary>
/// <param name="Instruments">The first instruments found, each with its symbol on the day asked.</param>
/// <param name="TotalCount">How many were found in all, those left out included.</param>
[BusMessage(BusMessageTypeIds.InstrumentSearchResult)]
public sealed partial record InstrumentSearchResult(IReadOnlyList<InstrumentSummary> Instruments, int TotalCount);
