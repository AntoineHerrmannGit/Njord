using Microsoft.Extensions.Logging.Abstractions;
using Njord.Bus.Delivery;
using Njord.Bus.Frames;
using Njord.Bus.Routing;
using Njord.Bus.Sockets;
using Njord.Bus.Tests.Samples;
using Njord.Bus.Topics;
using Njord.Domain.Time;
using Njord.Serialization;

namespace Njord.Bus.Tests.Sockets;

public sealed class ReplayTests : IAsyncLifetime
{
    private static readonly TimeSpan _patience = TimeSpan.FromSeconds(10);
    private static readonly BusTopic _quote1842 = new("md.quote.1842");
    private static readonly SocketBusSettings _fast = new()
    {
        Reconnection = new BusReconnection { InitialDelay = TimeSpan.FromMilliseconds(10), MaximumDelay = TimeSpan.FromMilliseconds(50) },
    };

    private readonly SocketBusFixture _bus = new();
    private readonly List<BusClient> _clients = [];
    private readonly Arrivals _arrivals = new();
    private SocketBusRouter? _router;
    private CuttableLink _link = null!;

    public async ValueTask InitializeAsync()
    {
        _link = new CuttableLink(_bus.SocketPath);
        _link.Start();
        await Task.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var client in _clients)
        {
            await client.DisposeAsync();
        }

        await _link.DisposeAsync();
        if (_router != null)
        {
            await _router.DisposeAsync();
        }

        await _bus.DisposeAsync();
        _arrivals.Dispose();
    }

    #region Catch-up after an outage

    [Fact]
    public async Task Subscriber_cut_off_a_while_gets_the_events_it_missed_in_order()
    {
        // Given a subscriber connected through a link, which received the first price
        await StartRouterAsync(SocketBusSettings.Default);
        var publisher = await ConnectAsync(_bus.SocketPath);
        var subscriber = await SubscribeThroughLinkAsync();
        await PublishAsync(publisher, 1);
        await _arrivals.WaitForAsync(1);

        // When the link is cut while 2 to 5 are published, then restored
        var lost = StateAsync(subscriber, BusConnectionState.Reconnecting);
        var reconnected = ReconnectedAsync(subscriber);
        _link.Cut();
        await lost;
        await PublishAsync(publisher, 2, 3, 4, 5);
        _link.Restore();
        await reconnected;

        // Then it gets every price, in order, without gap, though nothing was published since
        await _arrivals.WaitForAsync(5);
        Assert.Equal(["price 1", "price 2", "price 3", "price 4", "price 5"], _arrivals.Seen);
    }

    [Fact]
    public async Task Events_published_after_the_outage_follow_those_it_missed()
    {
        // Given a subscriber connected through a link, which received the first price
        await StartRouterAsync(SocketBusSettings.Default);
        var publisher = await ConnectAsync(_bus.SocketPath);
        var subscriber = await SubscribeThroughLinkAsync();
        await PublishAsync(publisher, 1);
        await _arrivals.WaitForAsync(1);

        // When the link is cut while 2 and 3 are published, then restored, and 4 published at once
        var lost = StateAsync(subscriber, BusConnectionState.Reconnecting);
        var reconnected = ReconnectedAsync(subscriber);
        _link.Cut();
        await lost;
        await PublishAsync(publisher, 2, 3);
        _link.Restore();
        await reconnected;
        await PublishAsync(publisher, 4);

        // Then
        await _arrivals.WaitForAsync(4);
        Assert.Equal(["price 1", "price 2", "price 3", "price 4"], _arrivals.Seen);
    }

    [Fact]
    public async Task Events_evicted_during_the_outage_are_reported_before_those_that_follow()
    {
        // Given a router keeping 3 events per topic, and a subscriber that received the first price
        await StartRouterAsync(new SocketBusSettings { Replay = new BusReplayLimits { MaximumEventsPerTopic = 3 } });
        var publisher = await ConnectAsync(_bus.SocketPath);
        var subscriber = await SubscribeThroughLinkAsync();
        await PublishAsync(publisher, 1);
        await _arrivals.WaitForAsync(1);

        // When 2 to 10 are published during the outage
        var lost = StateAsync(subscriber, BusConnectionState.Reconnecting);
        var reconnected = ReconnectedAsync(subscriber);
        _link.Cut();
        await lost;
        await PublishAsync(publisher, 2, 3, 4, 5, 6, 7, 8, 9, 10);
        _link.Restore();
        await reconnected;

        // Then 2 to 7 are reported gone, before 8 to 10
        await _arrivals.WaitForAsync(5);
        Assert.Equal(["price 1", "gap 2-7", "price 8", "price 9", "price 10"], _arrivals.Seen);
    }

    [Fact]
    public async Task Restarted_router_reports_that_anything_may_be_missing()
    {
        // Given a subscriber connected directly, which received a price
        await StartRouterAsync(SocketBusSettings.Default);
        var publisher = await ConnectAsync(_bus.SocketPath);
        var subscriber = await ConnectAsync(_bus.SocketPath);
        subscriber.Subscribe<PriceChanged>(new TopicPattern("md.quote.*"), Options(), _arrivals.OnPrice);
        await subscriber.FlushAsync(TestContext.Current.CancellationToken);
        await PublishAsync(publisher, 1);
        await _arrivals.WaitForAsync(1);

        // When the router restarts a minute later, its buffer lost
        var reconnected = ReconnectedAsync(subscriber);
        await _router!.DisposeAsync();
        Assert.True(_bus.Clock.TryAdvanceTo(_bus.Clock.Now + TimeSpanNs.FromSeconds(60)));
        await StartRouterAsync(SocketBusSettings.Default);
        await reconnected;

        // Then the subscriber is told
        await _arrivals.WaitForAsync(2);
        Assert.Equal(["price 1", "gap anything"], _arrivals.Seen);
    }

    #endregion

    #region Jump in the live flow

    [Fact]
    public async Task Jump_in_the_sequence_of_a_producer_is_filled_or_reported()
    {
        // Given a subscriber, and a raw producer
        await StartRouterAsync(SocketBusSettings.Default);
        var subscriber = await ConnectAsync(_bus.SocketPath);
        subscriber.Subscribe<PriceChanged>(new TopicPattern("md.quote.*"), Options(), _arrivals.OnPrice);
        await subscriber.FlushAsync(TestContext.Current.CancellationToken);
        using var producer = await RawBusPeer.ConnectAsync(_bus.SocketPath);
        await producer.GreetAsync(_bus.Catalogs, TimeSpan.FromMinutes(1));
        var identity = Guid.NewGuid();

        // When it publishes 1, 2, then 5: 3 and 4 never existed for the router
        foreach (var sequence in new long[] { 1, 2, 5 })
        {
            var envelope = BusEnvelope.Event(PriceChanged.MessageType, _quote1842, identity, sequence, _bus.Clock.Now);
            var payload = new byte[BusPayload.GetSize(new PriceChanged((int)sequence))];
            BusPayload.Write(payload, new PriceChanged((int)sequence));
            await producer.SendAsync(TransportMessage.Publish(new BusFrame(envelope, payload)));
        }

        // Then the subscriber asks the router, which has nothing more: 3 and 4 are reported, before 5
        await _arrivals.WaitForAsync(4);
        Assert.Equal(["price 1", "price 2", "gap 3-4", "price 5"], _arrivals.Seen);
    }

    #endregion

    private SubscriptionOptions Options()
        => new() { OnGap = _arrivals.OnGap };

    private async Task StartRouterAsync(SocketBusSettings settings)
    {
        _router = new SocketBusRouter(_bus.SocketPath, _bus.Catalogs, settings, _bus.Clock, _bus.Time, NullLogger<SocketBusRouter>.Instance);
        await _router.StartAsync(TestContext.Current.CancellationToken);
    }

    private async Task<BusClient> ConnectAsync(string socketPath)
    {
        var connector = new SocketBusConnector(socketPath, _bus.Catalogs, _fast, TimeProvider.System, NullLogger<SocketBusConnector>.Instance);
        var client = await BusClient.ConnectAsync(connector, _bus.Clock, TimeProvider.System, NullLogger<BusClient>.Instance, TestContext.Current.CancellationToken);
        _clients.Add(client);
        return client;
    }

    private async Task<BusClient> SubscribeThroughLinkAsync()
    {
        var subscriber = await ConnectAsync(_link.SocketPath);
        subscriber.Subscribe<PriceChanged>(new TopicPattern("md.quote.*"), Options(), _arrivals.OnPrice);
        await subscriber.FlushAsync(TestContext.Current.CancellationToken);
        return subscriber;
    }

    private static async Task PublishAsync(BusClient publisher, params int[] values)
    {
        foreach (var value in values)
        {
            await publisher.PublishAsync(_quote1842, new PriceChanged(value), TestContext.Current.CancellationToken);
        }

        await publisher.FlushAsync(TestContext.Current.CancellationToken);
    }

    private static Task ReconnectedAsync(BusClient client)
        => StateAsync(client, BusConnectionState.Connected);

    private static Task StateAsync(BusClient client, BusConnectionState state)
    {
        var reached = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        client.ConnectionStateChanged += (_, change) =>
        {
            if (change.State == state)
            {
                reached.TrySetResult();
            }
        };
        return reached.Task.WaitAsync(_patience, TestContext.Current.CancellationToken);
    }
}
