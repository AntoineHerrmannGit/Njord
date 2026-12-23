using Njord.Domain.MarketData;

namespace Njord.Backtest.Replay;

/// <summary>Days of a series that a replay needs and the local history does not have.</summary>
/// <param name="Series">The series.</param>
/// <param name="Days">Consecutive days.</param>
/// <param name="Reason">Why they cannot be replayed.</param>
public sealed record MissingHistory(SeriesKey Series, DayRange Days, MissingHistoryReason Reason);
