using BenchmarkDotNet.Attributes;
using Njord.Bus.Frames;
using Njord.Bus.Routing;
using Njord.Bus.Topics;
using Njord.Domain.Time;
using Njord.Serialization;

namespace Njord.Benchmarks.Routing;

/// <summary>
/// The cost of routing one event or one command, by number of subscriptions: through the topic tree of the router,
/// and through a plain scan of every subscription, the baseline that says what the tree is worth. Each client of a
/// screen listens to one instrument, a recorder to every quote, an archive to all the market data, and strategies to
/// their own topics, which an event of market data never matches.
/// </summary>
[MemoryDiagnoser]
public class RoutingBenchmarks
{
    private static readonly MessageTypeId _quote = new(1);

    private readonly RoutingTable _table = new();
    private readonly CountingReceiver _receiver = new();
    private SubscriptionRoute[] _routes = [];
    private BusFrame _event = null!;
    private BusFrame _command = null!;

    /// <summary>Subscriptions of all the clients together.</summary>
    [Params(100, 1_000, 10_000)]
    public int Subscriptions { get; set; }

    [GlobalSetup]
    public void Declare()
    {
        var routes = new List<SubscriptionRoute>
        {
            new(0, new TopicPattern("md.quote.*"), MessageKind.Event, _quote),
            new(1, new TopicPattern("md.>"), MessageKind.Event, _quote),
            new(2, new TopicPattern("exec.quote.place"), MessageKind.Command, _quote),
        };
        for (var id = routes.Count; id < Subscriptions; id++)
        {
            var pattern = id % 10 == 0
                ? new TopicPattern($"strategy.{id}.>")
                : new TopicPattern($"md.quote.{id}");
            routes.Add(new SubscriptionRoute(id, pattern, MessageKind.Event, _quote));
        }

        foreach (var route in routes)
        {
            _table.Add(_receiver, route);
        }

        _routes = [.. routes];
        var sentAt = new Timestamp(0);
        var instrument = Subscriptions - 1;
        _event = new BusFrame(BusEnvelope.Event(_quote, new BusTopic($"md.quote.{instrument}"), Guid.CreateVersion7(), 1, sentAt), ReadOnlyMemory<byte>.Empty);
        _command = new BusFrame(
            BusEnvelope.Command(_quote, new BusTopic("exec.quote.place"), Guid.CreateVersion7(), new BusTopic("_inbox.strategy"), sentAt), ReadOnlyMemory<byte>.Empty);
    }

    [Benchmark(Baseline = true)]
    public int EventThroughEverySubscription()
    {
        var delivered = 0;
        foreach (var route in _routes)
        {
            if (route.Accepts(_event.Envelope))
            {
                _receiver.Deliver(_event, route.Id);
                delivered++;
            }
        }

        return delivered;
    }

    [Benchmark]
    public int EventThroughTheTopicTree()
        => _table.Route(_event);

    [Benchmark]
    public int CommandThroughTheTopicTree()
        => _table.Route(_command);
}
