using BenchmarkDotNet.Attributes;
using Njord.Benchmarks.Routing;
using Njord.Bus.Frames;
using Njord.Bus.Routing;
using Njord.Bus.Topics;
using Njord.Domain.Time;
using Njord.Serialization;

namespace Njord.Benchmarks.Reliability;

/// <summary>
/// What keeping every event for replay (docs/04-protocole-bus.md §9.9) adds to routing it, in the router: the buffer
/// full, as in a session that has run for a while, each event recorded pushes the oldest of its topic out.
/// </summary>
[MemoryDiagnoser]
public class ReplayRecordingBenchmarks
{
    private const int Instruments = 100;
    private static readonly MessageTypeId _quote = new(1);

    private readonly RoutingTable _table = new();
    private readonly BusRouter _router = new(new CounterClock(), BusReplayLimits.Default);
    private readonly CountingReceiver _receiver = new();
    private readonly Guid _producer = Guid.CreateVersion7();
    private readonly BusTopic[] _topics = new BusTopic[Instruments];
    private readonly long[] _sequences = new long[Instruments];
    private int _next;

    [GlobalSetup]
    public void Declare()
    {
        var routes = new[]
        {
            new SubscriptionRoute(0, new TopicPattern("md.quote.*"), MessageKind.Event, _quote),
            new SubscriptionRoute(1, new TopicPattern("md.>"), MessageKind.Event, _quote),
        };
        foreach (var route in routes)
        {
            _table.Add(_receiver, route);
            _router.Subscribe(_receiver, route);
        }

        for (var instrument = 0; instrument < Instruments; instrument++)
        {
            _topics[instrument] = new BusTopic($"md.quote.{instrument}");
        }

        for (var warmUp = 0; warmUp < Instruments * BusReplayLimits.Default.MaximumEventsPerTopic; warmUp++)
        {
            _router.Dispatch(NextEvent());
        }
    }

    [Benchmark(Baseline = true)]
    public int RouteOnly()
        => _table.Route(NextEvent());

    [Benchmark]
    public void RecordAndRoute()
    {
        _router.Dispatch(NextEvent());
    }

    private BusFrame NextEvent()
    {
        var instrument = _next;
        _next = (_next + 1) % Instruments;
        _sequences[instrument]++;
        var envelope = BusEnvelope.Event(_quote, _topics[instrument], _producer, _sequences[instrument], new Timestamp(0));
        return new BusFrame(envelope, ReadOnlyMemory<byte>.Empty);
    }
}
