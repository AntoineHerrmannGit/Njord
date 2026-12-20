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
            var isPending = _latest.ContainsKey(topic);
            _latest[topic] = frame;
            if (!isPending)
            {
                _pendingTopics.Writer.TryWrite(topic);
            }
        }
    }

    public async ValueTask<BusFrame> DequeueAsync(CancellationToken cancellationToken)
    {
        var topic = await _pendingTopics.Reader.ReadAsync(cancellationToken).ConfigureAwait(false);
        lock (_gate)
        {
            _latest.Remove(topic, out var frame);
            return frame!;
        }
    }
}
