namespace Njord.Contracts.Backtests;

/// <summary>The main results of a backtest, in its currency; the others are in its files.</summary>
/// <param name="FinalEquity">Value at the end.</param>
/// <param name="Profit">Gain or loss, fees deducted.</param>
/// <param name="TotalReturn">Return over the period, e.g. 0.1; null when it has no meaning.</param>
/// <param name="SharpeRatio">Sharpe ratio, per year; null when it has no meaning.</param>
/// <param name="MaximumDrawdown">Deepest fall, e.g. 0.2; null when the value never fell.</param>
/// <param name="ClosedTrades">Number of positions closed.</param>
/// <param name="IncompleteDays">Days that lack a price or an exchange rate: the measures are not reliable when there are some.</param>
public sealed record BacktestSummary(
    decimal FinalEquity,
    decimal Profit,
    double? TotalReturn,
    double? SharpeRatio,
    double? MaximumDrawdown,
    int ClosedTrades,
    int IncompleteDays);
