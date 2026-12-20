using System.Threading.Channels;
using Njord.Bus.Frames;
using Njord.Bus.Topics;

namespace Njord.Bus.Delivery;

/// <summary>
/// Keeps only the latest frame of each topic not dequeued yet (<see cref="DeliveryMode.LatestPerTopic"/>). A newer frame
/// replaces the waiting one in place, so topics are still served in the order they first became pending.
/// </summary>
internal sealed class ConflatingQueue : ISubscriptionQueue
{
    private readonly Lock _gate = new();
    private readonly Dictionary<BusTopic, BusFrame> _latest = [];
    private readonly Channel<BusTopic> _pendingTopics = Channel.CreateUnbounded<BusTopic>(
        new UnboundedChannelOptions { SingleReader = true });

    public void Enqueue(BusFrame frame)
    {
        var topic = frame.Envelope.Topic;
        lock (_gate)
        {
            if (_latest.ContainsKey(topic))
            {
                _latest[topic] = frame;
                return;
            }

            var isQueued = _pendingTopics.Writer.TryWrite(topic);
            if (isQueued)
            {
                _latest[topic] = frame;
            }
        }
    }

    public bool TryDequeue(out BusFrame frame)
    {
        frame = null!;
        if (!_pendingTopics.Reader.TryRead(out var topic))
        {
            return false;
        }

        lock (_gate)
        {
            _latest.Remove(topic, out var latest);
            frame = latest!;
            return true;
        }
    }

    public ValueTask<bool> WaitToDequeueAsync(CancellationToken cancellationToken)
        => _pendingTopics.Reader.WaitToReadAsync(cancellationToken);

    public void Complete()
    {
        lock (_gate)
        {
            _pendingTopics.Writer.TryComplete();
        }
    }
}
