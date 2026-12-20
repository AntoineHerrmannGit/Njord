using Njord.Bus.Frames;
using Njord.Bus.InMemory;
using Njord.Bus.Routing;
using Njord.Bus.Tests.Samples;
using Njord.Bus.Topics;
using Njord.Domain.Time;
using Njord.Serialization;

namespace Njord.Bus.Tests.Routing;

public sealed class RoutingTreeTests : IAsyncLifetime
{
    private static readonly MessageTypeId _quote = new(100);
    private static readonly MessageTypeId _trade = new(101);
    private static readonly string[] _segments = ["a", "b", "c"];
    private static readonly Timestamp _now = Timestamp.FromDateTime(new DateTime(2026, 12, 18, 9, 0, 0, DateTimeKind.Utc));

    private readonly InMemoryBusHub _hub = new(new ReplayClock(_now));
    private readonly RecordingReceiver _receiver = new();
    private IBusConnection _connection = null!;

    public async ValueTask InitializeAsync()
        => _connection = await _hub.ConnectAsync(_receiver, TestContext.Current.CancellationToken);

    public ValueTask DisposeAsync()
        => _connection.DisposeAsync();

    #region Topic matching

    [Theory]
    [InlineData("md.quote.1842", "md.quote.1842", true)]
    [InlineData("md.quote.1842", "md.quote.7", false)]
    [InlineData("md.quote.*", "md.quote.1842", true)]
    [InlineData("md.quote.*", "md.quote", false)]
    [InlineData("md.quote.*", "md.quote.1842.bid", false)]
    [InlineData("md.*.1842", "md.trade.1842", true)]
    [InlineData("md.>", "md.quote", true)]
    [InlineData("md.>", "md.quote.1842", true)]
    [InlineData("md.>", "md", false)]
    [InlineData(">", "md", true)]
    [InlineData(">", "md.quote.1842", true)]
    [InlineData("*", "md", true)]
    [InlineData("*", "md.quote", false)]
    [InlineData("*.*.>", "md.quote", false)]
    [InlineData("*.*.>", "md.quote.1842", true)]
    [InlineData("md", "md.quote", false)]
    public async Task Event_reaches_the_subscription_when_its_pattern_matches_the_topic(string pattern, string topic, bool isReached)
    {
        // Given
        Subscribe(1, pattern, MessageKind.Event, _quote);

        // When
        await PublishAsync(topic, _quote);

        // Then
        Assert.Equal(isReached ? [1L] : [], _receiver.Deliveries);
    }

    [Fact]
    public async Task Routing_matches_exactly_the_subscriptions_a_linear_scan_would_find()
    {
        // Given many subscriptions with random patterns, kinds and types
        var random = new Random(20261220);
        var routes = new List<SubscriptionRoute>();
        for (var id = 1; id <= 300; id++)
        {
            var route = new SubscriptionRoute(
                id,
                new TopicPattern(RandomPattern(random)),
                random.Next(2) == 0 ? MessageKind.Event : MessageKind.Reply,
                PickType(random));
            routes.Add(route);
            _connection.Subscribe(route);
        }

        for (var trial = 0; trial < 1_000; trial++)
        {
            // When an event or a reply of a random type is sent on a random topic
            var topic = new BusTopic(RandomTopic(random));
            var envelope = random.Next(2) == 0
                ? BusEnvelope.Event(PickConcreteType(random), topic, Guid.NewGuid(), 1, _now)
                : BusEnvelope.Reply(PickConcreteType(random), topic, Guid.NewGuid(), _now);
            _receiver.Clear();
            await SendAsync(envelope);

            // Then it reaches each accepting subscription exactly once, and no other
            var expected = routes.Where(route => route.Accepts(envelope)).Select(route => route.Id).Order();
            Assert.Equal(expected, _receiver.Deliveries.Order());
        }
    }

    [Fact]
    public async Task Event_reaches_only_its_instrument_among_thousands_of_subscriptions()
    {
        // Given a display subscribed to the quotes of 2 000 instruments, one subscription each
        for (var instrument = 1; instrument <= 2_000; instrument++)
        {
            Subscribe(instrument, $"md.quote.{instrument}", MessageKind.Event, _quote);
        }

        // When a quote of instrument 1842 is published
        await PublishAsync("md.quote.1842", _quote);

        // Then only its subscription receives it
        Assert.Equal([1842L], _receiver.Deliveries);
    }

    #endregion

    #region Type and kind filtering

    [Fact]
    public async Task Event_reaches_the_subscriptions_to_its_type_and_to_any_type_only()
    {
        // Given subscriptions to quotes, to trades, to any type, and to commands
        Subscribe(1, "md.>", MessageKind.Event, _quote);
        Subscribe(2, "md.>", MessageKind.Event, _trade);
        Subscribe(3, "md.>", MessageKind.Event, MessageTypeId.None);
        Subscribe(4, "md.>", MessageKind.Command, _quote);

        // When a quote is published
        await PublishAsync("md.quote.1842", _quote);

        // Then the quote and any-type subscriptions receive it
        Assert.Equal([1L, 3L], _receiver.Deliveries.Order());
    }

    #endregion

    #region Subscription changes

    [Fact]
    public async Task Removed_subscription_no_longer_receives_events()
    {
        // Given two subscriptions on the same pattern, one then removed
        Subscribe(1, "md.quote.*", MessageKind.Event, _quote);
        Subscribe(2, "md.quote.*", MessageKind.Event, _quote);
        _connection.Unsubscribe(1);

        // When
        await PublishAsync("md.quote.1842", _quote);

        // Then
        Assert.Equal([2L], _receiver.Deliveries);
    }

    [Fact]
    public async Task Disconnected_client_no_longer_receives_events()
    {
        // Given a client that leaves while another stays
        var other = new RecordingReceiver();
        var otherConnection = await _hub.ConnectAsync(other, TestContext.Current.CancellationToken);
        otherConnection.Subscribe(new SubscriptionRoute(7, new TopicPattern("md.>"), MessageKind.Event, _quote));
        Subscribe(1, "md.>", MessageKind.Event, _quote);
        await _connection.DisposeAsync();

        // When
        await otherConnection.SendAsync(EventFrame("md.quote.1842", _quote), TestContext.Current.CancellationToken);

        // Then
        Assert.Empty(_receiver.Deliveries);
        Assert.Equal([7L], other.Deliveries);
    }

    #endregion

    #region Commands and requests

    [Fact]
    public async Task Commands_are_shared_in_turn_between_exact_and_wildcard_handlers()
    {
        // Given three handlers of the same command, through different patterns
        Subscribe(1, "job.run", MessageKind.Command, _quote);
        Subscribe(2, "job.*", MessageKind.Command, _quote);
        Subscribe(3, "job.>", MessageKind.Command, _quote);

        // When six commands are sent
        for (var count = 0; count < 6; count++)
        {
            await SendAsync(BusEnvelope.Command(_quote, new BusTopic("job.run"), Guid.NewGuid(), new BusTopic("_inbox.client"), _now));
        }

        // Then each handler receives exactly two
        Assert.Equal(6, _receiver.Deliveries.Count);
        Assert.Equal(2, _receiver.Deliveries.Count(delivered => delivered == 1));
        Assert.Equal(2, _receiver.Deliveries.Count(delivered => delivered == 2));
        Assert.Equal(2, _receiver.Deliveries.Count(delivered => delivered == 3));
    }

    #endregion

    private void Subscribe(long id, string pattern, MessageKind kind, MessageTypeId type)
        => _connection.Subscribe(new SubscriptionRoute(id, new TopicPattern(pattern), kind, type));

    private Task PublishAsync(string topic, MessageTypeId type)
        => SendAsync(BusEnvelope.Event(type, new BusTopic(topic), Guid.NewGuid(), 1, _now));

    private async Task SendAsync(BusEnvelope envelope)
        => await _connection.SendAsync(new BusFrame(envelope, ReadOnlyMemory<byte>.Empty), TestContext.Current.CancellationToken);

    private static BusFrame EventFrame(string topic, MessageTypeId type)
        => new(BusEnvelope.Event(type, new BusTopic(topic), Guid.NewGuid(), 1, _now), ReadOnlyMemory<byte>.Empty);

    private static string RandomTopic(Random random)
    {
        var length = random.Next(1, 5);
        return string.Join('.', Enumerable.Range(0, length).Select(_ => _segments[random.Next(_segments.Length)]));
    }

    private static string RandomPattern(Random random)
    {
        var length = random.Next(1, 5);
        var parts = new List<string>();
        for (var index = 0; index < length; index++)
        {
            var isLast = index == length - 1;
            var draw = random.Next(isLast ? 5 : 4);
            parts.Add(draw switch
            {
                3 => "*",
                4 => ">",
                _ => _segments[draw],
            });
        }

        return string.Join('.', parts);
    }

    private static MessageTypeId PickType(Random random)
        => random.Next(3) switch
        {
            0 => _quote,
            1 => _trade,
            _ => MessageTypeId.None,
        };

    private static MessageTypeId PickConcreteType(Random random)
        => random.Next(2) == 0 ? _quote : _trade;
}
