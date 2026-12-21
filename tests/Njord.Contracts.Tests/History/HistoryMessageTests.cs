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
        var command = new LoadHistory(_loadId, new InstrumentId(1842), "bars-1m", "MASSIVE", _monday, _monday.AddDays(4));

        Assert.Equal(command, RoundTrip(command));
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
