using Microsoft.Extensions.Logging.Abstractions;
using Njord.Bus.Delivery;
using Njord.Bus.Frames;
using Njord.Bus.Routing;
using Njord.Bus.Sockets;
using Njord.Bus.Tests.Samples;
using Njord.Bus.Topics;

namespace Njord.Bus.Tests.Sockets;

public sealed class BoundedQueueTests : IAsyncLifetime
{
    private const int ClientTooSlowEvent = 2013;
    private static readonly TimeSpan _patience = TimeSpan.FromSeconds(10);
    private static readonly SocketBusSettings _small = new() { QueueLimits = new BusQueueLimits { MaximumBytes = 1024 * 1024, MaximumMessages = 2_000 } };

    private readonly SocketBusFixture _bus = new();
    private readonly RecordingLogger<SocketBusRouter> _routerLog = new();
    private readonly List<BusClient> _clients = [];
    private SocketBusRouter _router = null!;
    private string _socketPath = null!;

    public async ValueTask InitializeAsync()
    {
        _socketPath = SocketBusFixture.NewSocketPath();
        _router = new SocketBusRouter(_socketPath, _bus.Catalogs, _small, _bus.Clock, _bus.Time, _routerLog);
        await _router.StartAsync(TestContext.Current.CancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var client in _clients)
        {
            await client.DisposeAsync();
        }

        await _router.DisposeAsync();
        await _bus.DisposeAsync();
        File.Delete(_socketPath);
    }

    #region Router

    [Fact]
    public async Task Client_that_stopped_reading_is_disconnected_and_the_others_keep_up()
    {
        // Given a client that stops reading once subscribed, a client that reads, and a publisher
        using var stuck = await RawBusPeer.ConnectAsync(_socketPath);
        await stuck.GreetAsync(_bus.Catalogs, TimeSpan.FromMinutes(1));
        await stuck.SendAsync(TransportMessage.Subscribe(new SubscriptionRoute(1, new TopicPattern("md.>"), MessageKind.Event, PriceChanged.MessageType)));
        await stuck.SendAsync(TransportMessage.Flush(1));
        Assert.Equal(TransportOpcode.Flushed, (await stuck.ReceiveAsync())?.Opcode);
        var reader = await ConnectAsync(SocketBusSettings.Default);
        var last = new TaskCompletionSource();
        reader.Subscribe<PriceChanged>(new TopicPattern("md.>"), DeliveryMode.EveryMessage, (price, _, _) =>
        {
            if (price.Value < 0)
            {
                last.TrySetResult();
            }

            return ValueTask.CompletedTask;
        });
        await reader.FlushAsync(TestContext.Current.CancellationToken);
        var publisher = await ConnectAsync(SocketBusSettings.Default);

        // When the publisher sends far more than the stuck client's queue and socket can hold
        for (var sent = 1; sent <= 1_000_000 && _routerLog.MessagesOf(ClientTooSlowEvent).Count == 0; sent++)
        {
            await publisher.PublishAsync(new BusTopic("md.quote.1842"), new PriceChanged(sent), TestContext.Current.CancellationToken);
            if (sent % 500 == 0)
            {
                await publisher.FlushAsync(TestContext.Current.CancellationToken);
            }
        }

        await publisher.PublishAsync(new BusTopic("md.quote.1842"), new PriceChanged(-1), TestContext.Current.CancellationToken);

        // Then only the stuck client is disconnected, and the reading client gets everything up to the last message
        var tooSlow = Assert.Single(_routerLog.MessagesOf(ClientTooSlowEvent));
        Assert.Contains("Bus client 1 ", tooSlow, StringComparison.Ordinal);
        await last.Task.WaitAsync(_patience, TestContext.Current.CancellationToken);
        Assert.Equal(BusConnectionState.Connected, reader.ConnectionState);
    }

    #endregion

    #region Client

    [Fact]
    public async Task Publisher_waits_for_room_while_the_router_does_not_read()
    {
        // Given a publisher connected to a router that stops reading once it welcomed it
        using var router = await FrozenRouterAsync();
        var publisher = await router.Connecting;

        // When it publishes until its queue is full
        var pending = PublishUntilWaiting(publisher);

        // Then it waits, and goes on once the router reads again
        Assert.False(pending.IsCompleted);
        router.StartDraining();
        await pending.AsTask().WaitAsync(_patience, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Publisher_waiting_for_room_never_hangs_when_the_router_is_lost()
    {
        // Given a publisher waiting for room, with a router that does not read
        using var router = await FrozenRouterAsync();
        var publisher = await router.Connecting;
        var pending = PublishUntilWaiting(publisher);

        // When the router goes away
        router.Dispose();

        // Then the wait ends: the message got in the queue just before the loss was seen, or was refused
        try
        {
            await pending.AsTask().WaitAsync(_patience, TestContext.Current.CancellationToken);
        }
        catch (BusDisconnectedException)
        {
            // Refused: nothing was sent.
        }

        // And the publisher soon learns that nothing leaves any more
        await Assert.ThrowsAsync<BusDisconnectedException>(async () =>
        {
            for (var sent = 0; sent < 1_000_000; sent++)
            {
                await publisher.PublishAsync(new BusTopic("md.quote.1842"), new PriceChanged(sent), TestContext.Current.CancellationToken)
                    .AsTask().WaitAsync(_patience, TestContext.Current.CancellationToken);
            }
        });
    }

    #endregion

    /// <summary>Publishes until a publish has to wait for room in the send queue; returns that publish.</summary>
    private static ValueTask PublishUntilWaiting(BusClient publisher)
    {
        for (var sent = 1; sent <= 1_000_000; sent++)
        {
            // A publish that is not done at once waits for room, or failed: the caller awaits it to know which.
            var publishing = publisher.PublishAsync(new BusTopic("md.quote.1842"), new PriceChanged(sent), TestContext.Current.CancellationToken);
            if (!publishing.IsCompletedSuccessfully)
            {
                return publishing;
            }
        }

        throw new InvalidOperationException("The publisher never had to wait.");
    }

    private async Task<BusClient> ConnectAsync(SocketBusSettings settings)
    {
        var connector = new SocketBusConnector(_socketPath, _bus.Catalogs, settings, _bus.Time, NullLogger<SocketBusConnector>.Instance);
        var client = await BusClient.ConnectAsync(connector, _bus.Clock, TimeProvider.System, NullLogger<BusClient>.Instance, TestContext.Current.CancellationToken);
        _clients.Add(client);
        return client;
    }

    private async Task<FrozenRouter> FrozenRouterAsync()
    {
        var router = new FrozenRouter(SocketBusFixture.NewSocketPath());
        var connector = new SocketBusConnector(router.SocketPath, _bus.Catalogs, _small, _bus.Time, NullLogger<SocketBusConnector>.Instance);
        router.Connecting = ConnectThroughAsync(connector);
        await router.WelcomeAsync();
        return router;
    }

    private async Task<BusClient> ConnectThroughAsync(SocketBusConnector connector)
    {
        var client = await BusClient.ConnectAsync(connector, _bus.Clock, TimeProvider.System, NullLogger<BusClient>.Instance, TestContext.Current.CancellationToken);
        _clients.Add(client);
        return client;
    }
}
