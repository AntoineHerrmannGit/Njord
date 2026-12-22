using Njord.Domain.Instruments;

namespace Njord.Contracts.Reference;

/// <summary>An instrument of the reference, as a screen shows it.</summary>
/// <param name="Instrument">Its technical identity, under which its data is stored.</param>
/// <param name="Symbol">Its Njord symbol.</param>
/// <param name="Name">Its name.</param>
public sealed record InstrumentSummary(InstrumentId Instrument, string Symbol, string Name);
