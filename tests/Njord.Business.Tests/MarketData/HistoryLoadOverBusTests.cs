using System.Collections.Concurrent;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Njord.Bus;
using Njord.Bus.Delivery;
using Njord.Bus.Sockets;
using Njord.Bus.Topics;
using Njord.Contracts.History;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Time;
using Njord.Host;
using Njord.Storage.Backends;
using Njord.Storage.MarketData;

namespace Njord.Business.Tests.MarketData;

/// <summary>
/// A researcher's process asks the Host, over the bus, for a week of Apple's minute bars before a backtest. The Host,
/// the only writer of the data folder, downloads what it lacks and tells each day as soon as it is stored; the process
/// then reads the days from the data folder itself: the data never travels on the bus.
/// </summary>
public sealed class HistoryLoadOverBusTests : IAsyncDisposable
{
    private static readonly TimeSpan _patience = TimeSpan.FromSeconds(10);
    private static readonly InstrumentId _apple = new(1842);
    private static readonly SeriesKey _appleMinutes = new(_apple, MarketDataType.Bars(BarPeriod.OneMinute), new DataSource("MASSIVE"));
    private static readonly DateOnly _monday = new(2026, 12, 14);
    private static readonly DateOnly _friday = new(2026, 12, 18);

    private readonly string _folder = Directory.CreateTempSubdirectory("njord-load-").FullName;
    private readonly string _socketPath = Path.Combine(Path.GetTempPath(), $"njord-{Guid.NewGuid():N}"[..14] + ".sock");
    private readonly ReplayClock _clock = new(DayRange.StartOf(_friday.AddDays(1)) + TimeSpanNs.FromSeconds(9 * 3_600));
    private readonly MassiveStub _massive = new();
    private readonly HttpClient _http;
    private IHost _host = null!;
    private BusClient _researcher = null!;

    public HistoryLoadOverBusTests()
    {
        _http = new HttpClient(_massive);
    }

    public async ValueTask DisposeAsync()
    {
        await _researcher.DisposeAsync();
        await _host.StopAsync(CancellationToken.None);
        _host.Dispose();
        _http.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task Week_asked_over_the_bus_is_told_day_by_day_then_read_from_the_data_folder()
    {
        // Given the desk's Host with its key of Massive, and Apple's opening bar published every day of the week
        await StartAsync();
        foreach (var day in new DayRange(_monday, _friday).Days)
        {
            _massive.PublishBar((DayRange.StartOf(day) + TimeSpanNs.FromSeconds((14 * 3_600) + (30 * 60))).Nanoseconds / 1_000_000, 250m);
        }

        // When the researcher asks for the week
        var load = await LoadAsync("bars-1m");

        // Then each day is told downloaded and complete, the load succeeds,
        // and the researcher reads the week from the data folder without the Host
        Assert.True(load.Acknowledgement.IsAccepted);
        Assert.Equal(new DayRange(_monday, _friday).Days, load.Days.Select(day => day.Day));
        Assert.All(load.Days, day => Assert.True(day.WasDownloaded && day.IsComplete && day.EventCount == 1));
        Assert.Equal(HistoryLoadOutcome.Succeeded, load.Finished!.Outcome);
        Assert.Equal(5, await CountBarsInDataFolderAsync());
    }

    [Fact]
    public async Task Week_asked_again_is_told_ready_without_calling_the_provider()
    {
        // Given a week already loaded
        await StartAsync();
        await LoadAsync("bars-1m");

        // When the researcher asks for it again
        var again = await LoadAsync("bars-1m");

        // Then every day is told already stored, and Massive was called once in all
        Assert.Equal(5, again.Days.Count);
        Assert.All(again.Days, day => Assert.False(day.WasDownloaded));
        Assert.Equal(HistoryLoadOutcome.Succeeded, again.Finished!.Outcome);
        Assert.Equal(1, _massive.Calls);
    }

    [Fact]
    public async Task Load_of_an_unknown_type_of_data_is_rejected_at_once()
    {
        // Given the desk's Host
        await StartAsync();

        // When the researcher asks for weekly bars, a type Njord does not know
        var load = await LoadAsync("bars-1w");

        // Then the command is rejected, saying why, and nothing is loaded
        Assert.False(load.Acknowledgement.IsAccepted);
        Assert.Contains("bars-1w", load.Acknowledgement.Reason, StringComparison.Ordinal);
        Assert.Equal(0, _massive.Calls);
    }

    private async Task StartAsync()
    {
        await File.WriteAllTextAsync(Path.Combine(_folder, "secrets.json"), """{ "massive.api_key": "free-plan-key" }""", TestContext.Current.CancellationToken);
        var builder = HostComposition.CreateBuilder([]);
        builder.Configuration.AddInMemoryCollection([
            new KeyValuePair<string, string?>($"{HostComposition.BusSection}:SocketPath", _socketPath),
            new KeyValuePair<string, string?>("Njord:Data:Folder", Path.Combine(_folder, "data")),
            new KeyValuePair<string, string?>("Njord:Data:SecretsFile", Path.Combine(_folder, "secrets.json")),
            new KeyValuePair<string, string?>("Njord:Data:ProviderCodes:0:Source", "MASSIVE"),
            new KeyValuePair<string, string?>("Njord:Data:ProviderCodes:0:Instrument", "1842"),
            new KeyValuePair<string, string?>("Njord:Data:ProviderCodes:0:Code", "AAPL")]);
        builder.Services.AddSingleton<IClock>(_clock);
        builder.Services.AddSingleton(_http);
        _host = builder.Build();
        await _host.StartAsync(TestContext.Current.CancellationToken);
        var connector = new SocketBusConnector(_socketPath, HostComposition.Catalogs, SocketBusSettings.Default, TimeProvider.System, NullLogger<SocketBusConnector>.Instance);
        _researcher = await BusClient.ConnectAsync(connector, _clock, TimeProvider.System, NullLogger<BusClient>.Instance, TestContext.Current.CancellationToken);
    }

    /// <summary>Asks for the week, following the load's events from before sending until it finishes or is rejected.</summary>
    private async Task<ObservedLoad> LoadAsync(string dataType)
    {
        var loadId = Guid.NewGuid();
        var days = new ConcurrentQueue<HistoryDayReady>();
        var finished = new TaskCompletionSource<HistoryLoadFinished>(TaskCreationOptions.RunContinuationsAsynchronously);
        var events = new TopicPattern(HistoryTopics.EventsOf(loadId));
        await using var daySubscription = _researcher.Subscribe<HistoryDayReady>(events, DeliveryMode.EveryMessage, (day, _, _) =>
        {
            days.Enqueue(day);
            return ValueTask.CompletedTask;
        });
        await using var endSubscription = _researcher.Subscribe<HistoryLoadFinished>(events, DeliveryMode.EveryMessage, (end, _, _) =>
        {
            finished.TrySetResult(end);
            return ValueTask.CompletedTask;
        });
        await _researcher.FlushAsync(TestContext.Current.CancellationToken);

        var command = new LoadHistory(loadId, _apple, dataType, "MASSIVE", _monday, _friday);
        var sent = await _researcher.SendAsync(new BusTopic(HistoryTopics.Load), command, _patience, TestContext.Current.CancellationToken);
        var acknowledgement = sent.Reply!;
        if (!acknowledgement.IsAccepted)
        {
            return new ObservedLoad(acknowledgement, [], null);
        }

        var end = await finished.Task.WaitAsync(_patience, TestContext.Current.CancellationToken);
        return new ObservedLoad(acknowledgement, days.ToList(), end);
    }

    private async Task<int> CountBarsInDataFolderAsync()
    {
        var store = new ParquetMarketDataStore(new LocalDiskBackend(Path.Combine(_folder, "data")));
        var count = 0;
        foreach (var day in new DayRange(_monday, _friday).Days)
        {
            var stored = await store.ReadDayAsync<Bar>(_appleMinutes, day, Timestamp.MaxValue, TestContext.Current.CancellationToken);
            count += stored!.Events.Length;
        }

        return count;
    }
}
