using Njord.Domain.MarketData;

namespace Njord.Backtest.Results;

/// <summary>Computes the measures of a backtest from its daily values and its round trips (BT-07).</summary>
public static class PerformanceAnalysis
{
    /// <summary>Weekdays of trading in a year, by convention.</summary>
    private const double DaysPerYear = 252d;

    private const double CalendarDaysPerYear = 365.25d;

    /// <summary>The measures of a backtest over <paramref name="days"/>, started with <paramref name="initialEquity"/>.</summary>
    public static PerformanceStatistics Analyse(
        decimal initialEquity, DayRange days, IReadOnlyList<EquityPoint> equity, IReadOnlyList<RoundTrip> roundTrips)
    {
        ArgumentNullException.ThrowIfNull(equity);
        ArgumentNullException.ThrowIfNull(roundTrips);
        var finalEquity = equity.Count == 0 ? initialEquity : equity[^1].Equity;
        var statistics = new PerformanceStatistics
        {
            FinalEquity = finalEquity,
            Profit = finalEquity - initialEquity,
            Fees = equity.Sum(point => point.Fees),
            MonthlyReturns = [],
            Trades = AnalyseTrades(roundTrips),
            IncompleteDays = equity.Count(point => !point.IsComplete),
        };

        // A return on a value of zero or less has no meaning.
        if (equity.Count == 0 || initialEquity <= 0m || equity.Any(point => point.Equity <= 0m))
        {
            return statistics;
        }

        var returns = DailyReturnsOf(initialEquity, equity);
        var growth = (double)(finalEquity / initialEquity);
        var averageEquity = equity.Average(point => point.Equity);
        return statistics with
        {
            TotalReturn = growth - 1d,
            AnnualReturn = Math.Pow(growth, CalendarDaysPerYear / days.Count) - 1d,
            Volatility = VolatilityOf(returns),
            SharpeRatio = RatioOf(returns, StandardDeviationOf(returns)),
            SortinoRatio = RatioOf(returns, DownsideDeviationOf(returns)),
            MaxDrawdown = DeepestDrawdownOf(initialEquity, equity),
            AverageGrossExposure = equity.Average(point => (double)(point.GrossExposure / point.Equity)),
            AverageNetExposure = equity.Average(point => (double)(point.NetExposure / point.Equity)),
            AnnualTurnover = (double)(equity.Sum(point => point.TradedValue) / averageEquity) * DaysPerYear / equity.Count,
            MonthlyReturns = MonthlyReturnsOf(initialEquity, equity),
        };
    }

    #region Returns and risk

    private static List<double> DailyReturnsOf(decimal initialEquity, IReadOnlyList<EquityPoint> equity)
    {
        var returns = new List<double>(equity.Count);
        var previous = initialEquity;
        foreach (var point in equity)
        {
            returns.Add((double)((point.Equity / previous) - 1m));
            previous = point.Equity;
        }

        return returns;
    }

    private static List<MonthlyReturn> MonthlyReturnsOf(decimal initialEquity, IReadOnlyList<EquityPoint> equity)
    {
        var months = new List<MonthlyReturn>();
        var previous = initialEquity;
        foreach (var month in equity.GroupBy(point => (point.Day.Year, point.Day.Month)))
        {
            var last = month.Last().Equity;
            months.Add(new MonthlyReturn(month.Key.Year, month.Key.Month, (double)((last / previous) - 1m)));
            previous = last;
        }

        return months;
    }

    private static double? VolatilityOf(List<double> returns)
    {
        var deviation = StandardDeviationOf(returns);
        return deviation is null ? null : deviation * Math.Sqrt(DaysPerYear);
    }

    /// <summary>The average return over a deviation, per year; null when nothing varied.</summary>
    private static double? RatioOf(List<double> returns, double? deviation)
        => deviation is null or 0d ? null : returns.Average() / deviation * Math.Sqrt(DaysPerYear);

    /// <summary>Standard deviation of a sample; null with less than two values.</summary>
    private static double? StandardDeviationOf(List<double> values)
    {
        if (values.Count < 2)
        {
            return null;
        }

        var average = values.Average();
        return Math.Sqrt(values.Sum(value => (value - average) * (value - average)) / (values.Count - 1));
    }

    /// <summary>Square root of the average squared fall, days without fall included.</summary>
    private static double? DownsideDeviationOf(List<double> returns)
        => returns.Count < 2 ? null : Math.Sqrt(returns.Average(value => value < 0d ? value * value : 0d));

    private static Drawdown? DeepestDrawdownOf(decimal initialEquity, IReadOnlyList<EquityPoint> equity)
    {
        Drawdown? deepest = null;
        var deepestPeak = 0m;
        var peak = initialEquity;
        DateOnly? peakDay = null;
        foreach (var point in equity)
        {
            if (deepest is not null && deepest.RecoveryDay is null && point.Equity >= deepestPeak)
            {
                deepest = deepest with { RecoveryDay = point.Day };
            }

            if (point.Equity >= peak)
            {
                peak = point.Equity;
                peakDay = point.Day;
                continue;
            }

            var depth = (double)((peak - point.Equity) / peak);
            if (deepest is null || depth > deepest.Depth)
            {
                deepest = new Drawdown(depth, peakDay, point.Day, RecoveryDay: null);
                deepestPeak = peak;
            }
        }

        return deepest;
    }

    #endregion

    #region Round trips

    private static TradeStatistics AnalyseTrades(IReadOnlyList<RoundTrip> roundTrips)
    {
        var valued = roundTrips.Where(trip => trip.ProfitInBase is not null).ToList();
        if (valued.Count == 0)
        {
            return new TradeStatistics { Count = 0 };
        }

        var profits = valued.Select(trip => trip.ProfitInBase!.Value).ToList();
        var wins = profits.Where(profit => profit > 0m).ToList();
        var losses = profits.Where(profit => profit < 0m).ToList();
        return new TradeStatistics
        {
            Count = profits.Count,
            WinningShare = (double)wins.Count / profits.Count,
            AverageWin = wins.Count == 0 ? null : wins.Average(),
            AverageLoss = losses.Count == 0 ? null : losses.Average(),
            Best = profits.Max(),
            Worst = profits.Min(),
            ProfitFactor = losses.Count == 0 ? null : (double)(wins.Sum() / -losses.Sum()),
            AverageDays = valued.Average(trip => (trip.ClosedAt - trip.OpenedAt).ToTimeSpan().TotalDays),
        };
    }

    #endregion
}
