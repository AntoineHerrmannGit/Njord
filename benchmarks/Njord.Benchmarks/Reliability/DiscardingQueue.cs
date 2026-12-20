using Njord.Bus;
using Njord.Bus.Delivery;
using Njord.Bus.Frames;

namespace Njord.Benchmarks.Reliability;

/// <summary>A subscription queue that counts what it receives and keeps nothing, so that a measure sees the tracking alone.</summary>
internal sealed class DiscardingQueue : ISubscriptionQueue
{
    public long Received { get; private set; }

    public bool Enqueue(BusFrame frame)
    {
        Received++;
        return true;
    }

    public void EnqueueGap(BusGap gap)
    {
        Received++;
    }

    public bool TryDequeue(out SubscriptionItem item)
    {
        item = default;
        return false;
    }

    public ValueTask<bool> WaitToDequeueAsync(CancellationToken cancellationToken)
        => ValueTask.FromResult(false);

    public void Complete()
    {
    }
}
