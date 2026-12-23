using Njord.Domain.Calendars;
using Njord.Domain.MarketData;
using static Njord.Backtest.Tests.Replay.ReplayFixture;

namespace Njord.Backtest.Tests.Replay;

public sealed class MarketReplayTests
{
    private static readonly MarketDataType _minutes = MarketDataType.Bars(BarPeriod.OneMinute);
    private static readonly MarketDataType _days = MarketDataType.Bars(BarPeriod.OneDay);

    private readonly ReplayFixture _fixture = new();

    [Fact]
    public async Task Series_are_merged_in_the_order_events_became_known()
    {
        var bars = await _fixture.StoreAsync(Series(1, _minutes), Bar(1, BarPeriod.OneMinute, At(Monday, "14:30:00"), 10m), Bar(1, BarPeriod.OneMinute, At(Tuesday, "14:30:00"), 11m));
        var trades = await _fixture.StoreAsync(Series(2, MarketDataType.Trades), Trade(2, At(Monday, "14:30:30"), 20m), Trade(2, At(Monday, "14:31:30"), 21m));

        var lines = await _fixture.ReplayAsync(Plan(bars, trades));

        Assert.Equal(["14 14:30:30 trade #2 20", "14 14:31:00 bar 1m #1 10", "14 14:31:30 trade #2 21", "15 14:31:00 bar 1m #1 11"], lines);
    }

    [Fact]
    public async Task Daily_bar_is_known_after_everything_of_its_day()
    {
        var days = await _fixture.StoreAsync(Series(1, _days), Bar(1, BarPeriod.OneDay, At(Monday, "00:00:00"), 10m), Bar(1, BarPeriod.OneDay, At(Tuesday, "00:00:00"), 11m));
        var trades = await _fixture.StoreAsync(Series(1, MarketDataType.Trades), Trade(1, At(Monday, "20:59:00"), 10m), Trade(1, At(Tuesday, "00:00:00"), 11m));

        var lines = await _fixture.ReplayAsync(Plan(days, trades));

        Assert.Equal(["14 20:59:00 trade #1 10", "15 00:00:00 bar 1d #1 10", "15 00:00:00 trade #1 11", "16 00:00:00 bar 1d #1 11"], lines);
    }

    [Fact]
    public async Task Events_of_the_same_instant_come_in_a_fixed_order()
    {
        var time = At(Monday, "14:31:00");
        var trades = await _fixture.StoreAsync(Series(1, MarketDataType.Trades), Trade(1, time, 1m), Trade(1, time, 2m));
        var quotes = await _fixture.StoreAsync(Series(1, MarketDataType.Quotes), Quote(1, time, 3m));
        var second = await _fixture.StoreAsync(Series(2, _minutes), Bar(2, BarPeriod.OneMinute, At(Monday, "14:30:00"), 4m));
        var first = await _fixture.StoreAsync(Series(1, _minutes), Bar(1, BarPeriod.OneMinute, At(Monday, "14:30:00"), 5m));
        var sessions = new TradingSessionSet([[new SessionWindow(At(Monday, "14:00:00"), time), new SessionWindow(time, At(Monday, "15:00:00"))]]);

        var lines = await _fixture.ReplayAsync(Plan(sessions, trades, quotes, second, first));

        Assert.Equal(
            ["14 14:00:00 open 0", "14 14:31:00 bar 1m #2 4", "14 14:31:00 bar 1m #1 5", "14 14:31:00 close 0", "14 14:31:00 open 0", "14 14:31:00 quote #1 3", "14 14:31:00 trade #1 1", "14 14:31:00 trade #1 2", "14 15:00:00 close 0"],
            lines);
    }

    [Fact]
    public async Task Late_trade_is_replayed_when_received_and_holds_back_the_next_ones_of_its_series()
    {
        var late = await _fixture.StoreAsync(Series(1, MarketDataType.Trades), Trade(1, At(Monday, "23:59:58"), 1m, secondsLate: 5), Trade(1, At(Tuesday, "00:00:01"), 2m));
        var onTime = await _fixture.StoreAsync(Series(2, MarketDataType.Trades), Trade(2, At(Tuesday, "00:00:01"), 3m, secondsLate: -4));

        var lines = await _fixture.ReplayAsync(Plan(late, onTime));

        Assert.Equal(["15 00:00:01 trade #2 3", "15 00:00:03 trade #1 1", "15 00:00:03 trade #1 2"], lines);
    }

    [Fact]
    public async Task Sessions_are_limited_to_the_period()
    {
        var trades = await _fixture.StoreAsync<Trade>(Series(1, MarketDataType.Trades));
        var sessions = new TradingSessionSet([[
            new SessionWindow(At(Monday.AddDays(-2), "22:00:00"), At(Monday.AddDays(-1), "21:00:00")),
            new SessionWindow(At(Monday.AddDays(-1), "22:00:00"), At(Monday, "21:00:00")),
            new SessionWindow(At(Tuesday, "22:00:00"), At(Tuesday.AddDays(1), "21:00:00"))]]);

        var lines = await _fixture.ReplayAsync(Plan(sessions, trades));

        Assert.Equal(["14 00:00:00 open 0", "14 21:00:00 close 0", "15 22:00:00 open 0"], lines);
    }

    [Fact]
    public async Task Error_of_the_handler_stops_the_replay()
    {
        var trades = await _fixture.StoreAsync(Series(1, MarketDataType.Trades), Trade(1, At(Monday, "14:30:00"), 1m), Trade(1, At(Tuesday, "14:30:00"), 2m));
        var replay = await _fixture.PrepareAsync(Plan(trades));
        var handler = new RecordingHandler(replay.Clock) { OnEvent = () => throw new NotSupportedException() };

        await Assert.ThrowsAsync<NotSupportedException>(() => replay.RunAsync(handler, TestContext.Current.CancellationToken));

        Assert.Single(handler.Lines);
        await Assert.ThrowsAsync<InvalidOperationException>(() => replay.RunAsync(handler, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Cancelled_replay_stops_before_the_next_event()
    {
        using var stop = new CancellationTokenSource();
        var trades = await _fixture.StoreAsync(Series(1, MarketDataType.Trades), Trade(1, At(Monday, "14:30:00"), 1m), Trade(1, At(Monday, "14:31:00"), 2m));
        var replay = await _fixture.PrepareAsync(Plan(trades));
        var handler = new RecordingHandler(replay.Clock) { OnEvent = stop.Cancel };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => replay.RunAsync(handler, stop.Token));

        Assert.Single(handler.Lines);
    }
}
