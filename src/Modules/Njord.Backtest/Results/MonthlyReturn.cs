namespace Njord.Backtest.Results;

/// <summary>The return of a month, from the last value of the month before.</summary>
/// <param name="Year">The year.</param>
/// <param name="Month">The month, from 1.</param>
/// <param name="Return">The return, e.g. 0.02.</param>
public sealed record MonthlyReturn(int Year, int Month, double Return);
