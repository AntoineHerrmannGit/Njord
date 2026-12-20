using Microsoft.Extensions.Logging.Abstractions;
using Njord.Bus.Delivery;
using Njord.Bus.Protocol;
using Njord.Bus.Sockets;
using Njord.Bus.Tests.Samples;
using Njord.Bus.Topics;
using Njord.Serialization;

namespace Njord.Bus.Tests.Sockets;

/// <summary>
/// Clients of these tests retry on real time, a few milliseconds apart: they wait for a router to come back, which
/// every assertion awaits within a bounded patience.
/// </summary>
public sealed class ReconnectionTests : IAsyncLifetime
{
    private static readonly SocketBusSettings _fast = new()
    {
        Reconnection = new BusReconnection { InitialDelay = TimeSpan.FromMilliseconds(10), MaximumDelay = TimeSpan.FromMilliseconds(50) },
    };

    private readonly SocketBusFixture _bus = new();
    private readonly List<BusClient> _clients = [];
    private readonly List<SocketBusRouter> _routers = [];

    public async ValueTask InitializeAsync()
        => await _bus.StartAsync();

    public async ValueTask DisposeAsync()
    {
        foreach (var client in _clients)
        {
            await client.DisposeAsync();
        }

        foreach (var router in _routers)
        {
            await router.DisposeAsync();
        }

        await _bus.DisposeAsync();
    }

    #region Router restart

    [Fact]
    public async Task Client_reconnects_once_the_router_restarts_and_keeps_its_subscriptions()
    {
        // Given a subscriber connected to the router
        var (subscriber, states) = await ConnectAsync();
        var received = SubscribePrices(subscriber);
        await subscriber.FlushAsync(TestContext.Current.CancellationToken);

        // When the router restarts
        await _bus.Router.DisposeAsync();
        Assert.Equal(BusConnectionState.Reconnecting, await states.NextAsync());
        await StartRouterAsync(_bus.Catalogs);
        Assert.Equal(BusConnectionState.Connected, await states.NextAsync());

        // Then what is published afterwards reaches it, through the subscription declared before the restart
        var (publisher, _) = await ConnectAsync();
        await publisher.PublishAsync(new BusTopic("md.quote.1842"), new PriceChanged(42), TestContext.Current.CancellationToken);
        Assert.Equal(42, (await received.NextAsync()).Value);
        Assert.Equal(BusConnectionState.Connected, subscriber.ConnectionState);
    }

    [Fact]
    public async Task Publishing_or_flushing_while_reconnecting_fails_at_once()
    {
        // Given a client whose router stopped
        var (client, states) = await ConnectAsync();
        await _bus.Router.DisposeAsync();
        Assert.Equal(BusConnectionState.Reconnecting, await states.NextAsync());

        // When / Then an event or a flush says nothing was sent
        await Assert.ThrowsAsync<BusDisconnectedException>(
            () => client.PublishAsync(new BusTopic("md.quote.1842"), new PriceChanged(1), TestContext.Current.CancellationToken).AsTask());
        await Assert.ThrowsAsync<BusDisconnectedException>(() => client.FlushAsync(TestContext.Current.CancellationToken).AsTask());
        Assert.Equal(BusConnectionState.Reconnecting, client.ConnectionState);
    }

    [Fact]
    public async Task Request_while_reconnecting_waits_for_the_router_within_its_timeout()
    {
        // Given a client whose router stopped
        var (client, states) = await ConnectAsync();
        await _bus.Router.DisposeAsync();
        Assert.Equal(BusConnectionState.Reconnecting, await states.NextAsync());

        // When it asks, and the router does not come back within the timeout
        var result = await client.RequestAsync<SquareRequest, SquareReply>(
            new BusTopic("math.square"), new SquareRequest(3), TimeSpan.FromMilliseconds(200), TestContext.Current.CancellationToken);

        // Then
        Assert.Equal(ReplyStatus.TimedOut, result.Status);
    }

    [Fact]
    public async Task Subscriptions_changed_while_reconnecting_are_declared_as_they_stand()
    {
        // Given a worker whose router stopped, which then subscribes to quotes and gives up handling jobs
        var (worker, states) = await ConnectAsync();
        var jobs = worker.Handle<PriceChanged>(new TopicPattern("backtest.run"), (_, _, _) => ValueTask.FromResult(CommandAcknowledgement.Accepted));
        await worker.FlushAsync(TestContext.Current.CancellationToken);
        await _bus.Router.DisposeAsync();
        Assert.Equal(BusConnectionState.Reconnecting, await states.NextAsync());
        var quotes = SubscribePrices(worker);
        await jobs.DisposeAsync();

        // When the router is back, with another worker handling jobs
        await StartRouterAsync(_bus.Catalogs);
        Assert.Equal(BusConnectionState.Connected, await states.NextAsync());
        var (other, _) = await ConnectAsync();
        other.Handle<PriceChanged>(new TopicPattern("backtest.run"), (_, _, _) => ValueTask.FromResult(CommandAcknowledgement.Accepted));
        await other.FlushAsync(TestContext.Current.CancellationToken);
        var (sender, _) = await ConnectAsync();
        await sender.PublishAsync(new BusTopic("md.quote.1842"), new PriceChanged(2), TestContext.Current.CancellationToken);
        var results = new List<RequestResult<CommandAcknowledgement>>();
        for (var job = 0; job < 4; job++)
        {
            results.Add(await sender.SendAsync(new BusTopic("backtest.run"), new PriceChanged(job), TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken));
        }

        // Then the quotes reach the first worker, and every job goes to the other one: none is lost on a handler given up
        Assert.Equal(2, (await quotes.NextAsync()).Value);
        Assert.All(results, result => Assert.Equal(ReplyStatus.Replied, result.Status));
    }

    [Fact]
    public async Task Closing_while_reconnecting_stops_the_retries()
    {
        // Given a client retrying to reach a stopped router
        var (client, states) = await ConnectAsync();
        await _bus.Router.DisposeAsync();
        Assert.Equal(BusConnectionState.Reconnecting, await states.NextAsync());

        // When
        await client.DisposeAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        // Then
        Assert.Equal(BusConnectionState.Closed, await states.NextAsync());
        Assert.Equal(BusConnectionState.Closed, client.ConnectionState);
    }

    #endregion

    #region Router not started yet

    [Fact]
    public async Task Client_started_before_the_router_connects_once_it_listens()
    {
        // Given a client connecting while no router listens yet
        var socketPath = SocketBusFixture.NewSocketPath();
        var connecting = BusClient.ConnectAsync(Connector(socketPath, _bus.Catalogs), _bus.Clock, TimeProvider.System, NullLogger<BusClient>.Instance, TestContext.Current.CancellationToken);
        await Task.Delay(100, TestContext.Current.CancellationToken);
        Assert.False(connecting.IsCompleted);

        // When the router starts
        await StartRouterAsync(_bus.Catalogs, socketPath);

        // Then the client connects and talks to it
        var client = await connecting.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        _clients.Add(client);
        Assert.Equal(BusConnectionState.Connected, client.ConnectionState);
        await client.FlushAsync(TestContext.Current.CancellationToken);
    }

    #endregion

    #region Refusal

    [Fact]
    public async Task Client_refused_at_reconnection_stops_retrying_and_says_why()
    {
        // Given a client whose router restarts with other contracts, as after an upgrade
        var (client, states) = await ConnectAsync();
        await _bus.Router.DisposeAsync();
        Assert.Equal(BusConnectionState.Reconnecting, await states.NextAsync());
        var upgraded = new BusCatalogSet([new BusCatalogIdentity(BusContractCatalog.Identity.Name, BusContractCatalog.Fingerprint + 1)]);

        // When
        await StartRouterAsync(upgraded);

        // Then the client is refused for good, and every send says why
        Assert.Equal(BusConnectionState.Refused, await states.NextAsync());
        Assert.Equal(BusConnectionState.Refused, client.ConnectionState);
        var failure = await Assert.ThrowsAsync<BusDisconnectedException>(
            () => client.PublishAsync(new BusTopic("md.quote.1842"), new PriceChanged(1), TestContext.Current.CancellationToken).AsTask());
        Assert.Contains("differs", failure.Message, StringComparison.Ordinal);
    }

    #endregion

    #region In memory

    [Fact]
    public async Task Client_in_memory_is_always_connected_until_closed()
    {
        // Given
        await using var client = await BusClient.ConnectAsync(
            _bus.Router.LocalConnector, _bus.Clock, TimeProvider.System, NullLogger<BusClient>.Instance, TestContext.Current.CancellationToken);

        // Then
        Assert.Equal(BusConnectionState.Connected, client.ConnectionState);
        await client.DisposeAsync();
        Assert.Equal(BusConnectionState.Closed, client.ConnectionState);
    }

    #endregion

    private static SocketBusConnector Connector(string socketPath, BusCatalogSet catalogs)
        => new(socketPath, catalogs, _fast, TimeProvider.System, NullLogger<SocketBusConnector>.Instance);

    private async Task<(BusClient Client, Inbox<BusConnectionState> States)> ConnectAsync()
    {
        var client = await BusClient.ConnectAsync(
            Connector(_bus.SocketPath, _bus.Catalogs), _bus.Clock, TimeProvider.System, NullLogger<BusClient>.Instance, TestContext.Current.CancellationToken);
        _clients.Add(client);
        var states = new Inbox<BusConnectionState>();
        client.ConnectionStateChanged += (_, change) => states.Add(change.State);
        return (client, states);
    }

    private async Task StartRouterAsync(BusCatalogSet catalogs, string? socketPath = null)
    {
        var router = new SocketBusRouter(socketPath ?? _bus.SocketPath, catalogs, SocketBusSettings.Default, _bus.Clock, _bus.Time, NullLogger<SocketBusRouter>.Instance);
        _routers.Add(router);
        await router.StartAsync(TestContext.Current.CancellationToken);
    }

    private static Inbox<PriceChanged> SubscribePrices(BusClient client)
    {
        var received = new Inbox<PriceChanged>();
        client.Subscribe<PriceChanged>(new TopicPattern("md.quote.>"), DeliveryMode.EveryMessage, (price, _, _) =>
        {
            received.Add(price);
            return ValueTask.CompletedTask;
        });
        return received;
    }
}
