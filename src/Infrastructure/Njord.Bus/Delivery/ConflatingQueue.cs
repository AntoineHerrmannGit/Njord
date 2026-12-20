using System.Threading.Channels;
using Njord.Bus.Frames;
using Njord.Bus.Topics;

namespace Njord.Bus.Delivery;

/// <summary>
/// Keeps only the latest frame of each topic not dequeued yet (<see cref="DeliveryMode.LatestPerTopic"/>). A newer frame
/// replaces the waiting one in place, so topics are still served in the order they first became pending. Gaps are
/// never conflated: each one keeps its place.
/// </summary>
internal sealed class ConflatingQueue : ISubscriptionQueue
{
    private readonly Lock _gate = new();
    private readonly Dictionary<BusTopic, BusFrame> _latest = [];

    /// <summary>The order of service: a frame stands for its topic, whose latest frame is served; a gap for itself.</summary>
    private readonly Channel<SubscriptionItem> _pending = Channel.CreateUnbounded<SubscriptionItem>(
        new UnboundedChannelOptions { SingleReader = true });

    public bool Enqueue(BusFrame frame)
    {
        var topic = frame.Envelope.Topic;
        lock (_gate)
        {
            if (_latest.ContainsKey(topic))
            {
                _latest[topic] = frame;
                return true;
            }

            var isQueued = _pending.Writer.TryWrite(new SubscriptionItem(frame, null));
            if (isQueued)
            {
                _latest[topic] = frame;
            }

            return true;
        }
    }

    public void EnqueueGap(BusGap gap)
    {
        lock (_gate)
        {
            _pending.Writer.TryWrite(new SubscriptionItem(null, gap));
        }
    }

    public bool TryDequeue(out SubscriptionItem item)
    {
        if (!_pending.Reader.TryRead(out var pending))
        {
            item = default;
            return false;
        }

        if (pending.Gap != null)
        {
            item = pending;
            return true;
        }

        lock (_gate)
        {
            _latest.Remove(pending.Frame!.Envelope.Topic, out var latest);
            item = new SubscriptionItem(latest, null);
            return true;
        }
    }

    public ValueTask<bool> WaitToDequeueAsync(CancellationToken cancellationToken)
        => _pending.Reader.WaitToReadAsync(cancellationToken);

    public void Complete()
    {
        lock (_gate)
        {
            _pending.Writer.TryComplete();
        }
    }
}
