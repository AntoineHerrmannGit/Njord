using System.Text.Json;
using Njord.Contracts.Backtests;
using Njord.Serialization;

namespace Njord.Contracts.Tests.Backtests;

public sealed class BacktestMessageTests
{
    private static readonly Guid _id = Guid.Parse("5d1e8f5c-0f8e-4a9e-9f5b-1d2e3f4a5b6c");
    private static readonly DateOnly _monday = new(2026, 12, 14);

    [Fact]
    public void Commands_and_progress_round_trip()
    {
        var run = new RunBacktest(_id, """{ "agent": "buy-and-hold" }""");
        var progressed = new BacktestProgressed(_id, _monday, 0.25);

        Assert.Equal(run, RoundTrip(run));
        Assert.Equal(new StopBacktest(_id), RoundTrip(new StopBacktest(_id)));
        Assert.Equal(new BacktestStarted(_id), RoundTrip(new BacktestStarted(_id)));
        Assert.Equal(progressed, RoundTrip(progressed));
    }

    [Fact]
    public void End_round_trips_on_the_bus_and_between_the_processes()
    {
        var missing = new MissingBacktestHistory("EQ:AAPL.US", _monday, "bars-1d", "MASSIVE", _monday, _monday.AddDays(1), IsIncomplete: true);
        var summary = new BacktestSummary(1_010.5m, 10.5m, 0.0105, null, 0.02, 3, 0);
        var finished = new BacktestFinished(_id, BacktestOutcome.Succeeded, ["A problem."], [missing], summary);

        foreach (var copy in new[] { RoundTrip(finished), JsonSerializer.Deserialize<BacktestFinished>(JsonSerializer.Serialize(finished))! })
        {
            Assert.Equal((finished.BacktestId, finished.Outcome, finished.Summary), (copy.BacktestId, copy.Outcome, copy.Summary));
            Assert.Equal(finished.Problems, copy.Problems);
            Assert.Equal(finished.Missing, copy.Missing);
        }
    }

    [Fact]
    public void Events_of_a_backtest_are_on_topics_named_after_it()
    {
        Assert.Equal("backtest.run.5d1e8f5c0f8e4a9e9f5b1d2e3f4a5b6c.started", BacktestTopics.Started(_id));
        Assert.Equal("backtest.run.5d1e8f5c0f8e4a9e9f5b1d2e3f4a5b6c.progress", BacktestTopics.Progress(_id));
        Assert.Equal("backtest.run.5d1e8f5c0f8e4a9e9f5b1d2e3f4a5b6c.finished", BacktestTopics.Finished(_id));
        Assert.Equal("backtest.run.5d1e8f5c0f8e4a9e9f5b1d2e3f4a5b6c.*", BacktestTopics.EventsOf(_id));
    }

    private static TMessage RoundTrip<TMessage>(TMessage message)
        where TMessage : IBusMessage<TMessage>
    {
        var buffer = new byte[message.GetSerializedSize()];
        BusPayload.Write(buffer, message);
        return BusPayload.Read<TMessage>(buffer);
    }
}
