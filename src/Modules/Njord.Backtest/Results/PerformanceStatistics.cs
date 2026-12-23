namespace Njord.Backtest.Results;

/// <summary>
/// Measures of a backtest (BT-07), in the base currency, on daily values. A measure is null when it has no meaning: a
/// single day, no variation, or a value that fell to zero.
/// </summary>
public sealed record PerformanceStatistics
{
    /// <summary>Value at the end.</summary>
    public required decimal FinalEquity { get; init; }

    /// <summary>Gain or loss over the period, fees deducted.</summary>
    public required decimal Profit { get; init; }

    /// <summary>Commissions and taxes paid.</summary>
    public required decimal Fees { get; init; }

    /// <summary>Return over the period, e.g. 0.1.</summary>
    public double? TotalReturn { get; init; }

    /// <summary>Return per year, compounded, over the calendar days of the backtest.</summary>
    public double? AnnualReturn { get; init; }

    /// <summary>Standard deviation of the daily returns, per year.</summary>
    public double? Volatility { get; init; }

    /// <summary>Average daily return over its standard deviation, per year; the risk-free rate is taken as zero.</summary>
    public double? SharpeRatio { get; init; }

    /// <summary>The same, counting only the falls as risk.</summary>
    public double? SortinoRatio { get; init; }

    /// <summary>The deepest fall; null when the value never fell.</summary>
    public Drawdown? MaxDrawdown { get; init; }

    /// <summary>Average market value of the positions, long and short added, over the value of the portfolio.</summary>
    public double? AverageGrossExposure { get; init; }

    /// <summary>Average market value of the positions, long less short, over the value of the portfolio.</summary>
    public double? AverageNetExposure { get; init; }

    /// <summary>Value bought and sold in a year over the average value of the portfolio.</summary>
    public double? AnnualTurnover { get; init; }

    /// <summary>The return of each month.</summary>
    public required IReadOnlyList<MonthlyReturn> MonthlyReturns { get; init; }

    /// <summary>The positions closed.</summary>
    public required TradeStatistics Trades { get; init; }

    /// <summary>Days whose value lacks a price or an exchange rate: when there are some, the measures are not reliable.</summary>
    public required int IncompleteDays { get; init; }
}
