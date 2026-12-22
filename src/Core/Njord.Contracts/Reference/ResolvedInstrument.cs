using Njord.Serialization;

namespace Njord.Contracts.Reference;

/// <summary>The answer to <see cref="ResolveInstrument"/>.</summary>
/// <param name="Instrument">The instrument, with its latest symbol; null when the symbol designates none that day.</param>
/// <param name="Reason">Why there is none, for a person to read; null when there is one.</param>
[BusMessage(BusMessageTypeIds.ResolvedInstrument)]
public sealed partial record ResolvedInstrument(InstrumentSummary? Instrument, string? Reason);
