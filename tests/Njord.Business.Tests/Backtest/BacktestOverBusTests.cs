using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Njord.Bus;
using Njord.Bus.Delivery;
using Njord.Bus.Sockets;
using Njord.Bus.Topics;
using Njord.Contracts.Backtests;
using Njord.Data.History;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using Njord.Host;
using Njord.Reference;

namespace Njord.Business.Tests.Backtest;

/// <summary>
/// A researcher asks the Host, over the bus, for a backtest of Apple. The Host runs it in a process of its own, with its
/// data and its market rules, and tells how it ended; the results are read from the data folder (BT-01, BT-07).
/// </summary>
public sealed class BacktestOverBusTests : IAsyncDisposable
{
    private static readonly TimeSpan _patience = TimeSpan.FromSeconds(30);
    private static readonly DataSource _massive = new("MASSIVE");
    private static readonly DateOnly _monday = new(2025, 11, 17);

    private readonly Guid _id = Guid.NewGuid();
    private readonly ConcurrentQueue<string> _events = new();
    private readonly TaskCompletionSource<BacktestFinished> _finished = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _started = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly string _folder = Directory.CreateTempSubdirectory("njord-bus-backtest-").FullName;
    private readonly string _socketPath = Path.Combine(Path.GetTempPath(), $"njord-{Guid.NewGuid():N}"[..14] + ".sock");
    private IHost _host = null!;
    private BusClient _researcher = null!;

    public async ValueTask DisposeAsync()
    {
        await _researcher.DisposeAsync();
        await _host.StopAsync(CancellationToken.None);
        _host.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task Backtest_asked_over_the_bus_runs_in_its_process_and_leaves_its_results()
    {
        // Given a Host that knows Apple and its week
        await StartAsync();
        await DefineAppleAsync(200m, 200m, 210m, 210m, 220m);

        // When the researcher asks to buy and hold it, with 10 000 dollars
        var finished = await RunAsync();

        // Then it is told started, then finished: 47 shares bought at 200.01 and worth 220
        Assert.Equal(BacktestOutcome.Succeeded, finished.Outcome);
        Assert.Equal(47m * 19.99m, finished.Summary!.Profit);
        Assert.Equal(0, finished.Summary.IncompleteDays);
        await _started.Task.WaitAsync(_patience, TestContext.Current.CancellationToken);

        // And its results are in the data folder
        Assert.True(File.Exists(Path.Combine(_folder, "runs", _id.ToString("N"), "manifest.json")));
    }

    [Fact]
    public async Task Missing_history_is_told_as_it_must_be_asked()
    {
        // Given a Host that knows Apple, but not its last two days
        await StartAsync();
        await DefineAppleAsync(200m, 200m, 210m);

        // When the researcher asks for the week
        var finished = await RunAsync();

        // Then nothing runs, and the days to load are named by the symbol
        Assert.Equal(BacktestOutcome.HistoryMissing, finished.Outcome);
        var expected = new MissingBacktestHistory("EQ:AAPL.US", _monday.AddDays(4), "bars-1d", "MASSIVE", _monday.AddDays(3), _monday.AddDays(4), IsIncomplete: false);
        Assert.Equal(expected, Assert.Single(finished.Missing));
        Assert.False(Directory.Exists(Path.Combine(_folder, "runs")));
    }

    [Fact]
    public async Task Backtests_wait_for_their_turn_and_can_be_stopped()
    {
        // Given a Host that runs one backtest at a time, each lasting until it is stopped
        await StartAsync(new("Njord:Backtest:MaximumWorkers", "1"), new("Njord:Backtest:WorkerPath", "sort"));
        await FollowAsync();
        var waiting = Guid.NewGuid();
        await SendAsync(new RunBacktest(_id, Request));
        await _started.Task.WaitAsync(_patience, TestContext.Current.CancellationToken);
        await SendAsync(new RunBacktest(waiting, Request));

        // When the researcher stops the one that waits, then the one that runs
        var stoppedWaiting = await StopAsync(waiting);
        var stopped = await StopAsync(_id);

        // Then both end stopped, and only the first had started
        Assert.True(stoppedWaiting.IsAccepted && stopped.IsAccepted);
        Assert.Equal(BacktestOutcome.Stopped, (await _finished.Task.WaitAsync(_patience, TestContext.Current.CancellationToken)).Outcome);
        Assert.Equal([$"started {_id:N}"], _events);
        Assert.False((await StopAsync(Guid.NewGuid())).IsAccepted);
    }

    [Fact]
    public async Task Request_that_cannot_be_read_is_refused_at_once()
    {
        await StartAsync();

        var reply = await _researcher.SendAsync(new BusTopic(BacktestTopics.Run), new RunBacktest(_id, "buy Apple"), _patience, TestContext.Current.CancellationToken);

        Assert.False(reply.Reply!.IsAccepted);
        Assert.Contains("cannot be read", reply.Reply.Reason, StringComparison.Ordinal);
    }

    private const string Request = """
        {
          "agent": "buy-and-hold",
          "firstDay": "2025-11-17",
          "lastDay": "2025-11-21",
          "initialCash": 10000,
          "currency": "USD",
          "source": "MASSIVE",
          "instruments": [ { "symbol": "EQ:AAPL.US", "prices": "bars-1d", "commission": {} } ]
        }
        """;

    private async Task StartAsync(params KeyValuePair<string, string?>[] settings)
    {
        _host = HostComposition.CreateBuilder([], [new("Njord:Data:Folder", _folder), new($"{HostComposition.BusSection}:SocketPath", _socketPath), .. settings]).Build();
        await _host.StartAsync(TestContext.Current.CancellationToken);
        var connector = new SocketBusConnector(_socketPath, HostComposition.Catalogs, SocketBusSettings.Default, TimeProvider.System, NullLogger<SocketBusConnector>.Instance);
        _researcher = await BusClient.ConnectAsync(connector, new ReplayClock(Timestamp.UnixEpoch), TimeProvider.System, NullLogger<BusClient>.Instance, TestContext.Current.CancellationToken);
    }

    /// <summary>Follows the starts of every backtest, and the end of the first one asked.</summary>
    private async Task FollowAsync()
    {
        _researcher.Subscribe<BacktestStarted>(new TopicPattern(BacktestTopics.EveryBacktest), DeliveryMode.EveryMessage, (start, _, _) =>
        {
            _events.Enqueue($"started {start.BacktestId:N}");
            _started.TrySetResult();
            return ValueTask.CompletedTask;
        });
        _researcher.Subscribe<BacktestFinished>(new TopicPattern(BacktestTopics.EventsOf(_id)), DeliveryMode.EveryMessage, (end, _, _) =>
        {
            _finished.TrySetResult(end);
            return ValueTask.CompletedTask;
        });
        await _researcher.FlushAsync(TestContext.Current.CancellationToken);
    }

    private async Task<BacktestFinished> RunAsync()
    {
        await FollowAsync();
        await SendAsync(new RunBacktest(_id, Request));
        return await _finished.Task.WaitAsync(_patience, TestContext.Current.CancellationToken);
    }

    private async Task SendAsync(RunBacktest command)
    {
        var sent = await _researcher.SendAsync(new BusTopic(BacktestTopics.Run), command, _patience, TestContext.Current.CancellationToken);
        Assert.True(sent.Reply!.IsAccepted);
    }

    private async Task<Njord.Bus.Protocol.CommandAcknowledgement> StopAsync(Guid id)
    {
        var sent = await _researcher.SendAsync(new BusTopic(BacktestTopics.Stop), new StopBacktest(id), _patience, TestContext.Current.CancellationToken);
        return sent.Reply!;
    }

    /// <summary>Registers Apple and stores a flat daily bar for the first days of the week.</summary>
    private async Task DefineAppleAsync(params decimal[] prices)
    {
        var symbol = NjordSymbol.Parse("EQ:AAPL.US");
        var reference = _host.Services.GetRequiredService<InstrumentReference>();
        await reference.RegisterAsync("Apple", symbol, new DateOnly(1980, 12, 12), [], TestContext.Current.CancellationToken);
        var apple = (await reference.ResolveAsync(symbol, _monday, TestContext.Current.CancellationToken))!.Value;
        var store = _host.Services.GetRequiredService<IMarketDataStore>();
        var series = new SeriesKey(apple, MarketDataType.Bars(BarPeriod.OneDay), _massive);
        var provenance = new DataProvenance(_massive, "stocks/bars", DayRange.StartOf(_monday.AddDays(7)), "1.0.0");
        for (var index = 0; index < prices.Length; index++)
        {
            var day = _monday.AddDays(index);
            var level = Price.FromDecimal(prices[index]);
            Bar[] bars = [new Bar(apple, BarPeriod.OneDay, DayRange.StartOf(day), level, level, level, level, Quantity.FromDecimal(1_000m))];
            await store.WriteDayAsync(new HistoryDay<Bar>(series, day, provenance, isComplete: true, bars), TestContext.Current.CancellationToken);
        }
    }
}
