using Njord.Backtest.Results;
using Njord.Domain.Currencies;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Time;
using Njord.Domain.Trading;

namespace Njord.Backtest.Tests.Results;

public sealed class PerformanceAnalysisTests
{
    private static readonly DateOnly _start = new(2026, 1, 30);

    [Fact]
    public void Returns_and_risk_come_from_the_daily_values()
    {
        // Daily returns: +10%, -10%, +10%, over January 30th to February 1st.
        var statistics = Analyse(110m, 99m, 108.9m);

        var deviation = Math.Sqrt(0.04 / 3);
        Assert.Equal((108.9m, 8.9m), (statistics.FinalEquity, statistics.Profit));
        AssertClose(0.089, statistics.TotalReturn);
        AssertClose(Math.Pow(1.089, 365.25 / 3) - 1, statistics.AnnualReturn);
        AssertClose(deviation * Math.Sqrt(252), statistics.Volatility);
        AssertClose(0.1 / 3 / deviation * Math.Sqrt(252), statistics.SharpeRatio);
        AssertClose(0.1 / 3 / Math.Sqrt(0.01 / 3) * Math.Sqrt(252), statistics.SortinoRatio);
        Assert.Collection(
            statistics.MonthlyReturns,
            january => Assert.Equal((2026, 1, -0.01), (january.Year, january.Month, Math.Round(january.Return, 12))),
            february => Assert.Equal((2026, 2, 0.1), (february.Year, february.Month, Math.Round(february.Return, 12))));
    }

    [Fact]
    public void Deepest_fall_has_its_days()
    {
        var statistics = Analyse(90m, 120m, 60m, 100m, 120m, 100m);

        Assert.Equal(new Drawdown(0.5, _start.AddDays(1), _start.AddDays(2), _start.AddDays(4)), statistics.MaxDrawdown);
        Assert.Equal(new Drawdown(0.25, null, _start.AddDays(1), null), Analyse(90m, 75m, 80m).MaxDrawdown);
        Assert.Null(Analyse(100m, 110m).MaxDrawdown);
    }

    [Fact]
    public void Exposure_turnover_and_fees_are_related_to_the_value()
    {
        EquityPoint[] equity =
        [
            new(_start, 100m, 0m, GrossExposure: 150m, NetExposure: 50m, TradedValue: 150m, Fees: 1m, IsComplete: true),
            new(_start.AddDays(1), 100m, 0m, GrossExposure: 50m, NetExposure: -50m, TradedValue: 50m, Fees: 2m, IsComplete: false),
        ];

        var statistics = PerformanceAnalysis.Analyse(100m, new DayRange(_start, _start.AddDays(1)), equity, []);

        Assert.Equal((1d, 0d, 252d), (statistics.AverageGrossExposure, statistics.AverageNetExposure, statistics.AnnualTurnover));
        Assert.Equal((3m, 1), (statistics.Fees, statistics.IncompleteDays));
        Assert.Null(statistics.SharpeRatio);
        Assert.Equal(0d, statistics.Volatility);
    }

    [Fact]
    public void Measures_without_meaning_are_left_empty()
    {
        Assert.Null(Analyse(110m).SharpeRatio);
        var ruined = Analyse(50m, -10m, 20m);
        Assert.Equal(-80m, ruined.Profit);
        Assert.Null(ruined.TotalReturn);
        Assert.Null(ruined.MaxDrawdown);
        Assert.Empty(ruined.MonthlyReturns);
        Assert.Equal(100m, Analyse().FinalEquity);
    }

    [Fact]
    public void Round_trips_are_split_between_gains_and_losses()
    {
        var statistics = PerformanceAnalysis.Analyse(100m, new DayRange(_start, _start), [], [Trip(30m, 1), Trip(10m, 2), Trip(-20m, 3), Trip(0m, 2), Trip(null, 9)]);

        Assert.Equal(
            new TradeStatistics
            {
                Count = 4,
                WinningShare = 0.5,
                AverageWin = 20m,
                AverageLoss = -20m,
                Best = 30m,
                Worst = -20m,
                ProfitFactor = 2,
                AverageDays = 2,
            },
            statistics.Trades);
        Assert.Equal(new TradeStatistics { Count = 0 }, Analyse(110m).Trades);
        Assert.Null(PerformanceAnalysis.Analyse(100m, new DayRange(_start, _start), [], [Trip(30m, 1)]).Trades.ProfitFactor);
    }

    private static PerformanceStatistics Analyse(params decimal[] values)
    {
        var equity = values.Select((value, index) => new EquityPoint(_start.AddDays(index), value, value, 0m, 0m, 0m, 0m, IsComplete: true)).ToList();
        return PerformanceAnalysis.Analyse(100m, new DayRange(_start, _start.AddDays(Math.Max(values.Length - 1, 0))), equity, []);
    }

    private static RoundTrip Trip(decimal? profit, int days)
    {
        var openedAt = DayRange.StartOf(_start);
        return new RoundTrip(
            new InstrumentId(1), OrderSide.Buy, openedAt, openedAt + TimeSpanNs.FromSeconds(days * 86_400L), new Money(profit ?? 0m, new Currency("USD")), profit);
    }

    private static void AssertClose(double expected, double? actual)
        => Assert.Equal(expected, actual!.Value, 1e-9);
}
