using Njord.Data.Sources;
using Njord.Domain.MarketData;

namespace Njord.Connector.Massive;

/// <summary>Consecutive days on which an instrument has the same ticker at Massive; a null code when it has none.</summary>
/// <param name="Code">The ticker and the class of the instrument, or null.</param>
/// <param name="Days">The days.</param>
internal sealed record CodeRun(ProviderCode? Code, DayRange Days);
