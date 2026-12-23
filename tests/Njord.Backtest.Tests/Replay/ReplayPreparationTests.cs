using Njord.Backtest.Replay;
using Njord.Domain.Calendars;
using Njord.Domain.MarketData;
using static Njord.Backtest.Tests.Replay.ReplayFixture;

namespace Njord.Backtest.Tests.Replay;

public sealed class ReplayPreparationTests
{
    private readonly ReplayFixture _fixture = new();

    [Fact]
    public async Task Everything_missing_is_told_at_once()
    {
        var unknown = Series(1, MarketDataType.Trades);
        var partial = Series(2, MarketDataType.Quotes);
        await _fixture.StoreDayAsync<Quote>(partial, Monday, isComplete: true);
        await _fixture.StoreDayAsync<Quote>(partial, Tuesday, isComplete: false);

        var result = await _fixture.Preparation.PrepareAsync(Plan(unknown, partial), TestContext.Current.CancellationToken);

        Assert.Null(result.Replay);
        Assert.Equal(
            [
                new MissingHistory(unknown, new DayRange(Monday, Tuesday), MissingHistoryReason.NotLoaded),
                new MissingHistory(partial, new DayRange(Tuesday, Tuesday), MissingHistoryReason.Incomplete),
            ],
            result.Missing);
    }

    [Fact]
    public async Task Day_loaded_after_the_date_of_knowledge_is_missing()
    {
        var trades = await _fixture.StoreAsync<Trade>(Series(1, MarketDataType.Trades));
        var endOfTuesday = DayRange.StartOf(Tuesday.AddDays(1));

        var result = await _fixture.Preparation.PrepareAsync(
            new ReplayPlan([trades], TradingSessionSet.Empty, DayRange.StartOf(Monday), endOfTuesday, asOf: endOfTuesday), TestContext.Current.CancellationToken);

        Assert.Equal(new DayRange(Tuesday, Tuesday), Assert.Single(result.Missing).Days);
    }

    [Fact]
    public void Plan_that_makes_no_sense_is_refused()
    {
        var trades = Series(1, MarketDataType.Trades);
        var from = DayRange.StartOf(Monday);
        var until = DayRange.StartOf(Tuesday);

        Assert.Throws<ArgumentException>(() => new ReplayPlan([], TradingSessionSet.Empty, from, until, until));
        Assert.Throws<ArgumentException>(() => new ReplayPlan([trades, trades], TradingSessionSet.Empty, from, until, until));
        Assert.Throws<ArgumentException>(() => new ReplayPlan([trades], TradingSessionSet.Empty, from, from, until));
        Assert.Throws<ArgumentException>(() => new ReplayPlan([trades], TradingSessionSet.Empty, from, until, from));
    }
}
