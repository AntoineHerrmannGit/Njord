using Njord.Contracts.History;
using Njord.Domain.Instruments;
using Njord.Serialization;

namespace Njord.Contracts.Tests.History;

public sealed class HistoryMessageTests
{
    private static readonly Guid _loadId = Guid.Parse("5d1e8f5c-0f8e-4a9e-9f5b-1d2e3f4a5b6c");
    private static readonly DateOnly _monday = new(2026, 12, 14);

    [Fact]
    public void Load_command_round_trips()
    {
        var asOfToday = new LoadHistory(_loadId, "EQ:AAPL.US", null, "bars-1m", "MASSIVE", _monday, _monday.AddDays(4));
        var asOfThen = asOfToday with { Symbol = "EQ:FB.US", SymbolDay = new DateOnly(2021, 6, 1) };

        Assert.Equal(asOfToday, RoundTrip(asOfToday));
        Assert.Equal(asOfThen, RoundTrip(asOfThen));
    }

    [Fact]
    public void Started_load_round_trips_with_its_symbols()
    {
        var before = new HistorySymbolPeriod("EQ:FB.US", new DateOnly(2022, 6, 6), new DateOnly(2022, 6, 8));
        var after = new HistorySymbolPeriod("EQ:META.US", new DateOnly(2022, 6, 9), new DateOnly(2022, 6, 10));

        var started = RoundTrip(new HistoryLoadStarted(_loadId, new InstrumentId(7), before.FirstDay, after.LastDay, [before, after]));

        Assert.Equal((_loadId, new InstrumentId(7)), (started.LoadId, started.Instrument));
        Assert.Equal((before.FirstDay, after.LastDay), (started.FirstDay, started.LastDay));
        Assert.Equal([before, after], started.Symbols);
    }

    [Fact]
    public void Day_ready_round_trips()
    {
        var ready = new HistoryDayReady(_loadId, _monday, 390, IsComplete: true, WasDownloaded: false);

        Assert.Equal(ready, RoundTrip(ready));
    }

    [Fact]
    public void Finished_load_round_trips_with_and_without_its_missing_days()
    {
        var failed = new HistoryLoadFinished(_loadId, HistoryLoadOutcome.ProviderFailed, "Too many calls.", _monday, _monday.AddDays(1));
        var succeeded = new HistoryLoadFinished(_loadId, HistoryLoadOutcome.Succeeded, null, null, null);

        Assert.Equal(failed, RoundTrip(failed));
        Assert.Equal(succeeded, RoundTrip(succeeded));
    }

    [Fact]
    public void Events_of_a_load_are_on_topics_named_after_it()
    {
        Assert.Equal("history.load", HistoryTopics.Load);
        Assert.Equal("history.load.5d1e8f5c0f8e4a9e9f5b1d2e3f4a5b6c.started", HistoryTopics.Started(_loadId));
        Assert.Equal("history.load.5d1e8f5c0f8e4a9e9f5b1d2e3f4a5b6c.day", HistoryTopics.DayReady(_loadId));
        Assert.Equal("history.load.5d1e8f5c0f8e4a9e9f5b1d2e3f4a5b6c.finished", HistoryTopics.Finished(_loadId));
        Assert.Equal("history.load.5d1e8f5c0f8e4a9e9f5b1d2e3f4a5b6c.*", HistoryTopics.EventsOf(_loadId));
    }

    private static TMessage RoundTrip<TMessage>(TMessage message)
        where TMessage : IBusMessage<TMessage>
    {
        var buffer = new byte[message.GetSerializedSize()];
        BusPayload.Write(buffer, message);
        return BusPayload.Read<TMessage>(buffer);
    }
}
