using Njord.Domain.Instruments;

namespace Njord.Reference;

/// <summary>An instrument found by a search, as a user sees it.</summary>
/// <param name="Id">Its technical identity.</param>
/// <param name="Symbol">Its Njord symbol on the day of the search.</param>
/// <param name="Name">Its name.</param>
public sealed record FoundInstrument(InstrumentId Id, NjordSymbol Symbol, string Name);
