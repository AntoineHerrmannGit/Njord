using Njord.Domain.MarketData;

namespace Njord.Backtest.Running;

/// <summary>How far a backtest is.</summary>
/// <param name="Day">The day it reaches.</param>
/// <param name="Fraction">The part of the days already reached, from 0 to 1.</param>
public readonly record struct BacktestProgress(DateOnly Day, double Fraction)
{
    /// <summary>The progress of a backtest over <paramref name="days"/> that reaches <paramref name="day"/>.</summary>
    public static BacktestProgress At(DateOnly day, DayRange days)
    {
        var elapsed = day.DayNumber - days.First.DayNumber;
        return new BacktestProgress(day, Math.Clamp((double)elapsed / days.Count, 0d, 1d));
    }
}
