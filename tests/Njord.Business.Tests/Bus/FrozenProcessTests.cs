using System.Buffers;
using System.Net.Sockets;
using Microsoft.Extensions.Logging.Abstractions;
using Njord.Bus;
using Njord.Bus.Frames;
using Njord.Bus.Protocol;
using Njord.Bus.Routing;
using Njord.Bus.Sockets;
using Njord.Bus.Topics;
using Njord.Contracts.MarketData;
using Njord.Domain.Instruments;
using Njord.Domain.Numerics;
using Njord.Domain.Time;

namespace Njord.Business.Tests.Bus;

/// <summary>
/// A process that freezes (deadlock, endless loop, overloaded machine) keeps its socket open: without heartbeats, the
/// Host would keep routing requests to it, and every caller would wait for its full timeout. Once a process has given
/// no sign of life for a minute, the Host drops it, and callers learn at once that nobody answers.
/// </summary>
public sealed class FrozenProcessTests : IAsyncLifetime
{
    private static readonly Timestamp _morning = Timestamp.FromDateTime(new DateTime(2026, 12, 18, 9, 30, 0, DateTimeKind.Utc));
    private static readonly TimeSpan _patience = TimeSpan.FromSeconds(10);

    /// <summary>Dead after a minute, debugger or not, so that the story holds when the tests are debugged.</summary>
    private static readonly BusLiveness _oneMinute = new() { DeadAfter = TimeSpan.FromMinutes(1), DeadAfterUnderDebugger = TimeSpan.FromMinutes(1) };

    private readonly ReplayClock _clock = new(_morning);
    private readonly BusCatalogSet _catalogs = new([Njord.Contracts.BusContractCatalog.Identity]);
    private readonly string _socketPath = Path.Combine(Path.GetTempPath(), $"njord-{Guid.NewGuid():N}"[..14] + ".sock");

    /// <summary>Time of the Host: it watches its processes as it passes.</summary>
    private readonly ManualTimeProvider _hostTime = new();

    /// <summary>Time of the strategy, which never passes: it is connected only after the Host time advanced.</summary>
    private readonly ManualTimeProvider _strategyTime = new();

    private readonly List<BusClient> _processes = [];
    private SocketBusRouter _host = null!;

    public async ValueTask InitializeAsync()
    {
        _host = new SocketBusRouter(_socketPath, _catalogs, _oneMinute, _clock, _hostTime, NullLogger<SocketBusRouter>.Instance);
        await _host.StartAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Frozen_pricing_process_is_dropped_after_a_minute_and_callers_learn_it_at_once()
    {
        // Given the pricing service, whose process freezes right after it declared its responder
        using var pricing = await StartPricingThatFreezesAsync();

        // When a minute passes without a sign of life from it
        for (var second = 0; second < 65; second += 5)
        {
            _hostTime.Advance(TimeSpan.FromSeconds(5));
        }

        // Then a strategy asking for a fair value learns at once that nobody answers, once the Host dropped it
        var strategy = await StartStrategyAsync();
        var question = new QuoteUpdate(new InstrumentId(1842), _morning, Price.FromDecimal(1m), Quantity.FromDecimal(1m), Price.FromDecimal(2m), Quantity.FromDecimal(1m));
        RequestResult<QuoteUpdate> answer;
        var attempts = 0;
        do
        {
            answer = await strategy.RequestAsync<QuoteUpdate, QuoteUpdate>(
                new BusTopic("pricing.fair-value"), question, TimeSpan.FromSeconds(1), TestContext.Current.CancellationToken);
            attempts++;
        }
        while (answer.Status != ReplyStatus.NoResponder && attempts < 20);

        Assert.Equal(ReplyStatus.NoResponder, answer.Status);
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var process in _processes)
        {
            await process.DisposeAsync();
        }

        await _host.DisposeAsync();
        File.Delete(_socketPath);
    }

    /// <summary>
    /// A process truly frozen: it says hello and declares its responder, then never sends nor reads anything again,
    /// and never reconnects.
    /// </summary>
    private async Task<Socket> StartPricingThatFreezesAsync()
    {
        var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        await socket.ConnectAsync(new UnixDomainSocketEndPoint(_socketPath), TestContext.Current.CancellationToken);
        var route = new SubscriptionRoute(1, new TopicPattern("pricing.fair-value"), MessageKind.Request, QuoteUpdate.MessageType);
        foreach (var message in new[] { TransportMessage.Hello(TransportCodec.ProtocolVersion, TimeSpan.FromMinutes(1), _catalogs), TransportMessage.Subscribe(route) })
        {
            var bytes = new byte[TransportCodec.GetSize(message)];
            TransportCodec.Write(bytes, message);
            await socket.SendAsync(bytes, TestContext.Current.CancellationToken);
        }

        // It freezes once welcomed: from then on the Host watches it.
        await ReceiveWelcomeAsync(socket);
        return socket;
    }

    private static async Task ReceiveWelcomeAsync(Socket socket)
    {
        using var patience = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        patience.CancelAfter(_patience);
        var received = Array.Empty<byte>();
        var chunk = new byte[256];
        while (true)
        {
            var buffer = new ReadOnlySequence<byte>(received);
            if (TransportCodec.TryRead(ref buffer, out var message))
            {
                Assert.Equal(TransportOpcode.Welcome, message.Opcode);
                return;
            }

            var count = await socket.ReceiveAsync(chunk, patience.Token);
            Assert.NotEqual(0, count);
            received = [.. received, .. chunk.AsSpan(0, count)];
        }
    }

    private async Task<BusClient> StartStrategyAsync()
    {
        var connector = new SocketBusConnector(_socketPath, _catalogs, _oneMinute, BusReconnection.Default, _strategyTime, NullLogger<SocketBusConnector>.Instance);
        var process = await BusClient.ConnectAsync(connector, _clock, TimeProvider.System, NullLogger<BusClient>.Instance, TestContext.Current.CancellationToken);
        _processes.Add(process);
        return process;
    }
}
