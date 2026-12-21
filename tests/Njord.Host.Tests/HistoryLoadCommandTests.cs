using Njord.Contracts.History;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;

namespace Njord.Host.Tests;

public sealed class HistoryLoadCommandTests
{
    private static readonly Guid _loadId = Guid.NewGuid();
    private static readonly DateOnly _monday = new(2026, 12, 14);

    [Fact]
    public void Command_reads_into_its_series_and_days()
    {
        var command = new LoadHistory(_loadId, new InstrumentId(1842), "bars-1m", "MASSIVE", _monday, _monday.AddDays(4));

        var load = HistoryLoadCommand.TryRead(command, out var rejection);

        Assert.Null(rejection);
        Assert.Equal(
            new HistoryLoadCommand(_loadId, new SeriesKey(new InstrumentId(1842), MarketDataType.Bars(BarPeriod.OneMinute), new DataSource("MASSIVE")), new DayRange(_monday, _monday.AddDays(4))),
            load);
    }

    [Theory]
    [InlineData("00000000-0000-0000-0000-000000000000", 1842, "trades", "MASSIVE", 0, "identifier")]
    [InlineData("5d1e8f5c-0f8e-4a9e-9f5b-1d2e3f4a5b6c", 0, "trades", "MASSIVE", 0, "instrument")]
    [InlineData("5d1e8f5c-0f8e-4a9e-9f5b-1d2e3f4a5b6c", 1842, "candles", "MASSIVE", 0, "candles")]
    [InlineData("5d1e8f5c-0f8e-4a9e-9f5b-1d2e3f4a5b6c", 1842, "trades", "massive", 0, "massive")]
    [InlineData("5d1e8f5c-0f8e-4a9e-9f5b-1d2e3f4a5b6c", 1842, "trades", "MASSIVE", -1, "before")]
    [InlineData("5d1e8f5c-0f8e-4a9e-9f5b-1d2e3f4a5b6c", 1842, "trades", "MASSIVE", HistoryLoadCommand.MaxDays, "at most")]
    public void Command_that_cannot_be_carried_out_is_rejected_saying_why(
        string loadId, int instrument, string dataType, string source, int extraDays, string reason)
    {
        var command = new LoadHistory(Guid.Parse(loadId), new InstrumentId(instrument), dataType, source, _monday, _monday.AddDays(extraDays));

        var load = HistoryLoadCommand.TryRead(command, out var rejection);

        Assert.Null(load);
        Assert.Contains(reason, rejection, StringComparison.Ordinal);
    }

    [Fact]
    public void Longest_load_is_accepted()
    {
        var command = new LoadHistory(_loadId, new InstrumentId(1842), "trades", "MASSIVE", _monday, _monday.AddDays(HistoryLoadCommand.MaxDays - 1));

        Assert.NotNull(HistoryLoadCommand.TryRead(command, out _));
    }

    [Fact]
    public void Topics_of_a_load_are_valid_and_matched_by_its_patterns()
    {
        var loadId = Guid.NewGuid();

        var events = new Bus.Topics.TopicPattern(HistoryTopics.EventsOf(loadId));
        var every = new Bus.Topics.TopicPattern(HistoryTopics.EveryLoad);
        Assert.True(events.Matches(new Bus.Topics.BusTopic(HistoryTopics.Finished(loadId))));
        Assert.True(every.Matches(new Bus.Topics.BusTopic(HistoryTopics.DayReady(loadId))));
        Assert.False(every.Matches(new Bus.Topics.BusTopic(HistoryTopics.Load)));
    }
}
