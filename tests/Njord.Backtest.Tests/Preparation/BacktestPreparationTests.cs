using Njord.Backtest.Tests.Running;
using Njord.Domain.CorporateActions;
using Njord.Domain.Instruments;
using Njord.Domain.Instruments.Terms;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;
using Njord.Execution.Simulation;
using static Njord.Backtest.Tests.Running.BacktestFixture;

namespace Njord.Backtest.Tests.Preparation;

public sealed class BacktestPreparationTests
{
    private readonly BacktestFixture _fixture = new();

    [Fact]
    public async Task Everything_wrong_is_told_at_once()
    {
        var british = Define(new InstrumentId(5), new EquityTerms(EquityKind.CommonStock), currency: new Currency("GBP"));
        var option = Define(new InstrumentId(6), OptionOn(new InstrumentId(99), SettlementMethod.Cash));
        var definition = Definition(ShareInstrument(), british, option) with
        {
            PriceSeries = new Dictionary<InstrumentId, SeriesKey> { [Share] = Series(british.Id, Daily), [british.Id] = Series(british.Id, Daily) },
            WatchedSeries = [Series(Future, Daily), new SeriesKey(british.Id, Daily, new DataSource("OTHER"))],
            Commissions = new Dictionary<InstrumentId, CommissionSchedule> { [Share] = CommissionSchedule.Free, [option.Id] = CommissionSchedule.Free },
        };
        await _fixture.StoreCorporateActionsAsync(new SpinOff(Share, Monday, DayRange.StartOf(Monday), StockIndex, new ShareRatio(1, 3)));

        var result = await _fixture.PrepareAsync(definition);

        Assert.Null(result.Backtest);
        Assert.Collection(
            result.Problems,
            problem => Assert.StartsWith("Instrument #5 has no commission schedule", problem, StringComparison.Ordinal),
            problem => Assert.Contains("cannot give the price of Instrument #1", problem, StringComparison.Ordinal),
            problem => Assert.Equal("No series gives the price of Instrument #6.", problem),
            problem => Assert.StartsWith("The series #2/bars-1d/TEST is about an instrument", problem, StringComparison.Ordinal),
            problem => Assert.StartsWith("Two sources give the same data: #5/bars-1d/TEST and #5/bars-1d/OTHER", problem, StringComparison.Ordinal),
            problem => Assert.Contains("is settled on #99", problem, StringComparison.Ordinal),
            problem => Assert.StartsWith("Amounts in GBP cannot be valued in USD", problem, StringComparison.Ordinal),
            problem => Assert.StartsWith("Spin-off 1:3 of #3", problem, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Index_is_only_watched_and_a_pair_values_another_currency()
    {
        var index = Define(StockIndex, new IndexTerms(IndexReturnType.PriceReturn));
        var option = Define(new InstrumentId(6), OptionOn(StockIndex, SettlementMethod.Cash));
        var british = Define(new InstrumentId(5), new EquityTerms(EquityKind.CommonStock), currency: new Currency("GBP"));
        var pair = Define(new InstrumentId(7), new FxTerms(new Currency("GBP"), Usd));
        foreach (var instrument in new[] { StockIndex, option.Id, british.Id, pair.Id })
        {
            await _fixture.StoreDailyAsync(instrument, 1m);
        }

        var result = await _fixture.PrepareAsync(Definition(index, option, british, pair));

        Assert.Empty(result.Problems);
        Assert.NotNull(result.Backtest);
    }

    [Theory]
    [InlineData(SettlementMethod.Cash, 0)]
    [InlineData(SettlementMethod.Physical, 1)]
    public async Task Option_that_delivers_needs_an_underlying_that_can_be_traded(SettlementMethod settlement, int problems)
    {
        var definition = Definition(Define(StockIndex, new IndexTerms(IndexReturnType.PriceReturn)), Define(new InstrumentId(6), OptionOn(StockIndex, settlement)));

        var result = await _fixture.PrepareAsync(definition);

        Assert.Equal(problems, result.Problems.Count);
    }

    [Fact]
    public async Task Missing_history_is_told_series_by_series()
    {
        var result = await _fixture.PrepareAsync(Definition(ShareInstrument()));

        Assert.Null(result.Backtest);
        Assert.Empty(result.Problems);
        Assert.Equal(Period, Assert.Single(result.Missing).Days);
    }

    [Fact]
    public async Task Instrument_of_another_time_and_wrong_settings_are_refused_before_the_start()
    {
        var expired = Define(Future, new FutureTerms("ES", new ContractMonth(2026, 9), new DateOnly(2026, 9, 18), SettlementMethod.Cash, null));
        await _fixture.StoreDailyAsync(Share);

        var result = await _fixture.PrepareAsync(Definition(expired));

        Assert.Equal("Instrument #2 did not exist from 2026-12-14 to 2026-12-21.", Assert.Single(result.Problems));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => _fixture.PrepareAsync(Definition(ShareInstrument()) with { Fills = new FillSettings { SlippageTicks = -1 } }));
    }

    private static OptionTerms OptionOn(InstrumentId underlying, SettlementMethod settlement)
        => new(underlying, OptionRight.Call, Price.FromDecimal(10m), ExerciseStyle.European, Monday.AddDays(3), settlement);
}
