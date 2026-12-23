using Njord.Domain.CorporateActions;
using Njord.Domain.Currencies;
using Njord.Domain.Instruments;
using Njord.Domain.Instruments.Terms;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using Njord.Domain.Trading;
using Njord.Engine.Trading;
using Njord.Execution.Simulation;
using static Njord.Backtest.Tests.Running.BacktestFixture;

namespace Njord.Backtest.Tests.Running;

public sealed class PreparedBacktestTests
{
    private readonly BacktestFixture _fixture = new();

    [Fact]
    public async Task Order_is_filled_by_the_next_bar_and_the_agent_hears_of_it_before_the_bar()
    {
        await _fixture.StoreDailyAsync(Share, 100m, 110m, 120m, 120m, 120m, 130m);
        var agent = new ScriptedAgent { AtBar = BuyOnce(100m) };

        var result = await _fixture.RunAsync(Definition(ShareInstrument()), agent);

        Assert.Equal(
            ["14 14:30 open", "14 21:00 close", "15 00:00 bar 1d #1 100", "15 14:30 open", "15 21:00 close", "16 00:00 filled 100 at 110, holding 100", "16 00:00 bar 1d #1 110"],
            agent.Lines.Take(7));

        // Friday's bar, known on Saturday, belongs to Friday; the week-end has no value of its own.
        Assert.Equal([14, 15, 16, 17, 18, 21], result.Equity.Select(point => point.Day.Day));
        Assert.Equal([100_000m, 100_000m, 101_000m, 101_000m, 101_000m, 102_000m], result.Equity.Select(point => point.Equity));
        Assert.Equal((11_000m, 11_000m, 89_000m), (result.Equity[1].GrossExposure, result.Equity[1].TradedValue, result.Equity[1].Cash));
        Assert.Equal(["Submitted", "Accepted", "Filled"], result.Journal.Select(entry => entry.Kind));
        Assert.Equal(Quantity.FromDecimal(100m), Assert.Single(result.FinalPositions).Quantity);
        Assert.Equal(2_000m, result.Statistics.Profit);
        Assert.Empty(result.RoundTrips);
    }

    [Fact]
    public async Task Price_series_that_is_not_watched_stays_hidden_from_the_agent()
    {
        var minute = MarketDataType.Bars(BarPeriod.OneMinute);
        await _fixture.StoreDailyAsync(Share, 100m, 110m);
        var opening = DayRange.StartOf(Monday.AddDays(1)) + TimeSpanNs.FromSeconds((14 * 3_600) + (30 * 60));
        await _fixture.StoreAsync(Series(Share, minute), FlatBar(Share, BarPeriod.OneMinute, opening, 104m), FlatBar(Share, BarPeriod.OneMinute, opening + TimeSpanNs.FromSeconds(60), 106m));
        var definition = Definition(ShareInstrument()) with { PriceSeries = new Dictionary<InstrumentId, SeriesKey> { [Share] = Series(Share, minute) } };
        var agent = new ScriptedAgent { AtBar = BuyOnce(10m) };

        var result = await _fixture.RunAsync(definition, agent);

        // Filled at the opening rather than by the daily bar, and valued by the last minute.
        Assert.Contains("15 14:31 filled 10 at 104, holding 10", agent.Lines);
        Assert.DoesNotContain(agent.Lines, line => line.Contains("1m", StringComparison.Ordinal));
        Assert.Equal(100_020m, result.Equity[^1].Equity);
    }

    [Fact]
    public async Task Position_that_changes_side_ends_a_round_trip_and_its_fees_are_counted_once()
    {
        await _fixture.StoreDailyAsync(Share, 100m, 100m, 110m, 105m, 105m, 105m);
        var definition = Definition(ShareInstrument()) with { Commissions = new Dictionary<InstrumentId, CommissionSchedule> { [Share] = new() { PerOrder = 1m } } };
        var orders = new Queue<(OrderSide Side, decimal Quantity)>([(OrderSide.Buy, 10m), (OrderSide.Sell, 30m), (OrderSide.Buy, 20m)]);
        var agent = new ScriptedAgent
        {
            AtBar = (session, _) =>
            {
                if (orders.TryDequeue(out var order))
                {
                    Submit(session, order.Side, order.Quantity);
                }
            },
        };

        var result = await _fixture.RunAsync(definition, agent);

        Assert.Equal(
            [(OrderSide.Buy, new Money(98m, Usd), 98m), (OrderSide.Sell, new Money(99m, Usd), 99m)],
            result.RoundTrips.Select(trip => (trip.Side, trip.Profit, trip.ProfitInBase ?? 0m)));
        Assert.Equal([0m, 1m, 1m, 1m, 0m, 0m], result.Equity.Select(point => point.Fees));
        Assert.Equal((3m, 197m), (result.Statistics.Fees, result.Statistics.Profit));
    }

    [Fact]
    public async Task Split_and_dividend_change_neither_the_value_nor_the_round_trip()
    {
        // The share is split 4:1 on Wednesday and detaches 1 dollar on Thursday, paid on Sunday.
        await _fixture.StoreDailyAsync(Share, 400m, 400m, 100m, 99m, 99m, 99m);
        var recordedAt = DayRange.StartOf(Monday);
        await _fixture.StoreCorporateActionsAsync(
            new Split(Share, Monday.AddDays(2), recordedAt, new ShareRatio(4, 1)),
            new CashDividend(Share, Monday.AddDays(3), recordedAt, new Money(1m, Usd), Monday.AddDays(6)));

        var agent = new ScriptedAgent { AtBar = BuyOnce(10m) };

        var result = await _fixture.RunAsync(Definition(ShareInstrument()), agent);

        Assert.Contains("16 05:00 Split, holding 40", agent.Lines);
        Assert.All(result.Equity, point => Assert.Equal(100_000m, point.Equity));
        Assert.Equal([96_000m, 96_040m], result.Equity.Skip(4).Select(point => point.Cash));
        Assert.Equal(["Split", "CashDividend"], result.Journal.Skip(3).Select(entry => entry.Kind));
        Assert.Empty(result.RoundTrips);
    }

    [Fact]
    public async Task Future_expires_with_the_last_bar_of_its_last_day()
    {
        await _fixture.StoreDailyAsync(Future, 6_000m, 6_000m, 6_010m, 6_020m);
        var future = Define(Future, new FutureTerms("ES", new ContractMonth(2026, 12), Monday.AddDays(3), SettlementMethod.Cash, null), multiplier: 50m);
        var agent = new ScriptedAgent { AtBar = BuyOnce(1m) };

        var result = await _fixture.RunAsync(Definition(future), agent);

        Assert.Contains("18 00:00 SettledInCash #2", agent.Lines);
        Assert.Equal(101_000m, result.Equity[^1].Cash);
        Assert.Equal(1_000m, Assert.Single(result.RoundTrips).ProfitInBase);
        Assert.Empty(result.FinalPositions);
    }

    [Fact]
    public async Task Contract_that_ends_during_the_backtest_needs_no_history_afterwards()
    {
        // The option on the share ends on Wednesday, in the money by 5: 100 shares are delivered at 95 for each contract.
        var wednesday = Monday.AddDays(2);
        var call = Define(Future, new OptionTerms(Share, OptionRight.Call, Price.FromDecimal(95m), ExerciseStyle.American, wednesday, SettlementMethod.Physical), multiplier: 100m);
        await _fixture.StoreDailyAsync(Share, 100m, 100m, 100m, 100m, 100m, 100m);
        await _fixture.StoreAsync(Series(call.Id, Daily), new DayRange(Monday, wednesday), Period.Days.Take(3).Select(day => FlatBar(call.Id, BarPeriod.OneDay, DayRange.StartOf(day), 5m)).ToArray());
        var isBought = false;
        var agent = new ScriptedAgent
        {
            AtBar = (session, bar) =>
            {
                if (bar.Instrument == call.Id && !isBought)
                {
                    session.Submit(OrderRequest.Market(call.Id, OrderSide.Buy, Quantity.FromDecimal(1m), TimeInForce.GoodTillCancelled));
                    isBought = true;
                }
            },
        };

        var result = await _fixture.RunAsync(Definition(ShareInstrument(), call), agent);

        Assert.Equal((Share, Quantity.FromDecimal(100m)), (Assert.Single(result.FinalPositions).Instrument, result.FinalPositions[0].Quantity));
        Assert.Equal(100_000m, result.Statistics.FinalEquity);
        Assert.Equal(0, result.Statistics.IncompleteDays);
    }

    [Fact]
    public async Task Progress_is_told_day_by_day()
    {
        await _fixture.StoreDailyAsync(Share, 100m);
        var days = new RecordingProgress();
        var prepared = (await _fixture.PrepareAsync(Definition(ShareInstrument()))).Backtest!;

        await prepared.RunAsync(new ScriptedAgent(), days, TestContext.Current.CancellationToken);

        Assert.Equal([14, 15, 16, 17, 18, 21], days.Reached.Select(progress => progress.Day.Day));
        Assert.Equal([0d, 0.125, 0.25, 0.375, 0.5, 0.875], days.Reached.Select(progress => progress.Fraction));
    }

    [Fact]
    public async Task Same_backtest_gives_the_same_result_and_a_prepared_one_runs_once()
    {
        await _fixture.StoreDailyAsync(Share, 100m, 110m, 90m, 95m);
        var definition = Definition(ShareInstrument());

        var first = await _fixture.RunAsync(definition, new ScriptedAgent { AtBar = BuyOnce(100m) });
        var second = await _fixture.RunAsync(definition, new ScriptedAgent { AtBar = BuyOnce(100m) });
        Assert.Equal(first.Equity, second.Equity);
        Assert.Equal(first.Journal, second.Journal);

        var prepared = (await _fixture.PrepareAsync(definition)).Backtest!;
        await prepared.RunAsync(new ScriptedAgent(), TestContext.Current.CancellationToken);
        await Assert.ThrowsAsync<InvalidOperationException>(() => prepared.RunAsync(new ScriptedAgent(), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Error_of_the_agent_stops_the_backtest()
    {
        await _fixture.StoreDailyAsync(Share, 100m);
        var agent = new ScriptedAgent { AtBar = (_, _) => throw new NotSupportedException() };

        await Assert.ThrowsAsync<NotSupportedException>(() => _fixture.RunAsync(Definition(ShareInstrument()), agent));
    }

    [Fact]
    public async Task Agent_reads_its_session_and_manages_its_orders()
    {
        await _fixture.StoreDailyAsync(Share, 100m, 100m);
        var agent = new ScriptedAgent
        {
            AtStart = session =>
            {
                Assert.False(session.IsMarketOpen(Share));
                Assert.Equal(Usd, session.SpecOf(Share).Currency);
                Assert.Throws<ArgumentException>(() => session.SpecOf(StockIndex));
                var limit = session.Submit(OrderRequest.Limit(Share, OrderSide.Buy, Quantity.FromDecimal(1m), Price.FromDecimal(50m), TimeInForce.GoodTillCancelled));
                Assert.Equal([limit], session.OpenOrdersOn(Share));
                Assert.Equal(OrderRejectionReason.None, session.Cancel(limit));
                Assert.Equal(OrderStatus.Cancelled, session.OrderOf(limit).Status);
                Submit(session, OrderSide.Buy, 1m);
                session.CancelAll(Share);
                Assert.Empty(session.OpenOrdersOn(Share));
            },
        };

        var result = await _fixture.RunAsync(Definition(ShareInstrument()), agent);

        Assert.Equal(["Submitted", "Cancelled", "Submitted", "Cancelled"], result.Journal.Select(entry => entry.Kind));
    }

    private static Action<ITradingSession, Bar> BuyOnce(decimal quantity)
    {
        var isDone = false;
        return (session, bar) =>
        {
            if (!isDone)
            {
                session.Submit(OrderRequest.Market(bar.Instrument, OrderSide.Buy, Quantity.FromDecimal(quantity), TimeInForce.GoodTillCancelled));
                isDone = true;
            }
        };
    }

    private static void Submit(ITradingSession session, OrderSide side, decimal quantity)
        => session.Submit(OrderRequest.Market(Share, side, Quantity.FromDecimal(quantity), TimeInForce.GoodTillCancelled));
}
