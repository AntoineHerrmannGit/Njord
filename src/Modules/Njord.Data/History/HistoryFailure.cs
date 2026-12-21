using Njord.Data.Sources;
using Njord.Domain.MarketData;

namespace Njord.Data.History;

/// <summary>Why the history could not give the data asked for, and which days were at stake.</summary>
/// <param name="Reason">The kind of failure.</param>
/// <param name="Days">The days that could not be had.</param>
/// <param name="ProviderFailure">What the provider said, when it failed.</param>
public sealed record HistoryFailure(HistoryFailureReason Reason, DayRange Days, ProviderFailure? ProviderFailure);
