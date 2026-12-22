using System.Collections.Concurrent;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Njord.Bus;
using Njord.Bus.Protocol;
using Njord.Bus.Sockets;
using Njord.Bus.Topics;
using Njord.Contracts.MarketData;
using Njord.Domain.Instruments;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using Njord.Host;
using Njord.Platform.Time;

namespace Njord.Business.Tests.Bus;

/// <summary>
/// A market-making strategy asks the quoting engine to place a quote on an instrument. If its link to the Host breaks
/// before the acknowledgement comes back, the strategy cannot know whether the quote was placed: the bus sends the
/// command again once reconnected, and the quote must still be placed only once, or the desk would show twice the
/// size it means to. The bus remembers the commands handled; the engine also keeps the identifier of each command in
/// its own book, which survives a restart of its process.
/// </summary>
public sealed class OrderOnceTests : IAsyncDisposable
{
    private static readonly Timestamp _morning = Timestamp.FromDateTime(new DateTime(2026, 12, 18, 9, 0, 0, DateTimeKind.Utc));
    private static readonly TimeSpan _patience = TimeSpan.FromSeconds(10);
    private static readonly BusTopic _placeQuote = new("exec.quote.place");
    private static readonly SocketBusSettings _fastReconnection = new()
    {
        Reconnection = new BusReconnection { InitialDelay = TimeSpan.FromMilliseconds(10), MaximumDelay = TimeSpan.FromMilliseconds(50) },
    };

    private readonly string _socketPath = Path.Combine(Path.GetTempPath(), $"njord-{Guid.NewGuid():N}"[..14] + ".sock");
    private readonly SystemClock _clock = new();
    private readonly List<BusClient> _processes = [];

    /// <summary>The quotes the engine placed, by command identifier: its durable book, shared by its successive processes.</summary>
    private readonly ConcurrentDictionary<Guid, QuoteUpdate> _engineBook = new();

    private int _commandsHandled;
    private IHost _host = null!;
    private CuttableLink _link = null!;

    [Fact]
    public async Task Quote_whose_acknowledgement_is_lost_is_placed_once()
    {
        // Given the quoting engine, and a strategy whose link breaks as soon as its command reaches the engine
        await StartHostAsync();
        await StartEngineAsync(cutsTheStrategyOff: true);
        var strategy = await StartProcessAsync(_link.SocketPath);
        var lost = StateAsync(strategy, BusConnectionState.Reconnecting);

        // When the strategy asks for a quote, and its link comes back
        var placing = strategy.SendAsync(_placeQuote, Quote(5_000m), _patience, TestContext.Current.CancellationToken);
        await lost;
        _link.Restore();
        var acknowledgement = await placing;

        // Then the quote is acknowledged, placed once, and the engine handled the command once
        Assert.True(acknowledgement.Reply!.IsAccepted);
        Assert.Single(_engineBook);
        Assert.Equal(1, _commandsHandled);
    }

    [Fact]
    public async Task Quote_sent_again_after_the_engine_restarted_is_not_placed_twice()
    {
        // Given the quoting engine, and a strategy whose link breaks as soon as its command reaches the engine
        await StartHostAsync();
        var engine = await StartEngineAsync(cutsTheStrategyOff: true);
        var strategy = await StartProcessAsync(_link.SocketPath);
        var lost = StateAsync(strategy, BusConnectionState.Reconnecting);
        var placing = strategy.SendAsync(_placeQuote, Quote(5_000m), _patience, TestContext.Current.CancellationToken);
        await lost;

        // When the engine restarts meanwhile, its memory of the commands lost, then the strategy's link comes back
        await engine.DisposeAsync();
        _processes.Remove(engine);
        await StartEngineAsync(cutsTheStrategyOff: false);
        _link.Restore();
        var acknowledgement = await placing;

        // Then the new engine found the command in its book: acknowledged, placed once though handled twice
        Assert.True(acknowledgement.Reply!.IsAccepted);
        Assert.Single(_engineBook);
        Assert.Equal(2, _commandsHandled);
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var process in _processes)
        {
            await process.DisposeAsync();
        }

        await _link.DisposeAsync();
        await _host.StopAsync(CancellationToken.None);
        _host.Dispose();
        File.Delete(_socketPath);
    }

    private static QuoteUpdate Quote(decimal bid)
        => new(new InstrumentId(1842), _morning, Price.FromDecimal(bid), Quantity.FromDecimal(10m), Price.FromDecimal(bid + 0.25m), Quantity.FromDecimal(10m));

    private async Task StartHostAsync()
    {
        var builder = HostComposition.CreateBuilder([]);
        builder.Configuration.AddInMemoryCollection([
            new KeyValuePair<string, string?>($"{HostComposition.BusSection}:SocketPath", _socketPath),
            new KeyValuePair<string, string?>("Njord:Data:Folder", _socketPath + "-data")]);
        _host = builder.Build();
        await _host.StartAsync(TestContext.Current.CancellationToken);
        _link = new CuttableLink(_socketPath);
        _link.Start();
    }

    /// <summary>
    /// The quoting engine places each quote once per command identifier, checked in its own book; the first engine
    /// may cut the strategy off right after placing, so that the acknowledgement is lost.
    /// </summary>
    private async Task<BusClient> StartEngineAsync(bool cutsTheStrategyOff)
    {
        var engine = await StartProcessAsync(_socketPath);
        engine.Handle<QuoteUpdate>(new TopicPattern("exec.quote.place"), (quote, context, _) =>
        {
            Interlocked.Increment(ref _commandsHandled);
            _engineBook.TryAdd(context.MessageId, quote);
            if (cutsTheStrategyOff)
            {
                _link.Cut();
            }

            return ValueTask.FromResult(CommandAcknowledgement.Accepted);
        });
        await engine.FlushAsync(TestContext.Current.CancellationToken);
        return engine;
    }

    private async Task<BusClient> StartProcessAsync(string socketPath)
    {
        var connector = new SocketBusConnector(socketPath, HostComposition.Catalogs, _fastReconnection, TimeProvider.System, NullLogger<SocketBusConnector>.Instance);
        var process = await BusClient.ConnectAsync(connector, _clock, TimeProvider.System, NullLogger<BusClient>.Instance, TestContext.Current.CancellationToken);
        _processes.Add(process);
        return process;
    }

    private static Task StateAsync(BusClient process, BusConnectionState state)
    {
        var reached = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        process.ConnectionStateChanged += (_, change) =>
        {
            if (change.State == state)
            {
                reached.TrySetResult();
            }
        };
        return reached.Task.WaitAsync(_patience, TestContext.Current.CancellationToken);
    }
}
