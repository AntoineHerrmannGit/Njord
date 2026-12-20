using BenchmarkDotNet.Attributes;
using Njord.Bus.Delivery;
using Njord.Bus.Frames;
using Njord.Bus.Topics;
using Njord.Domain.Time;
using Njord.Serialization;

namespace Njord.Benchmarks.Reliability;

/// <summary>
/// What following the sequence numbers of each source (docs/04-protocole-bus.md §9.9) adds to delivering an event to
/// a subscription, in the client, when nothing is missing.
/// </summary>
[MemoryDiagnoser]
public class SequenceTrackingBenchmarks
{
    private const int Instruments = 100;
    private static readonly MessageTypeId _quote = new(1);

    private readonly DiscardingQueue _queue = new();
    private readonly Guid _producer = Guid.CreateVersion7();
    private readonly BusTopic[] _topics = new BusTopic[Instruments];
    private readonly long[] _sequences = new long[Instruments];
    private SequenceTracker _tracker = null!;
    private int _next;

    [GlobalSetup]
    public void Declare()
    {
        _tracker = new SequenceTracker(CatchUpStrategy.Replay, _queue, (_, _) => { });
        for (var instrument = 0; instrument < Instruments; instrument++)
        {
            _topics[instrument] = new BusTopic($"md.quote.{instrument}");
        }
    }

    [Benchmark(Baseline = true)]
    public void DeliverOnly()
    {
        _queue.Enqueue(NextEvent());
    }

    [Benchmark]
    public void TrackAndDeliver()
    {
        _tracker.Accept(NextEvent());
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
