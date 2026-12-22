using Njord.Serialization;

namespace Njord.Contracts.Reference;

/// <summary>Request to the Host: which instrument a Njord symbol designates. Answered by <see cref="ResolvedInstrument"/>.</summary>
/// <param name="Symbol">The Njord symbol, e.g. <c>EQ:AAPL.US</c>.</param>
/// <param name="Day">The day on which it designates the instrument; null for today.</param>
[BusMessage(BusMessageTypeIds.ResolveInstrument)]
public sealed partial record ResolveInstrument(string Symbol, DateOnly? Day);
