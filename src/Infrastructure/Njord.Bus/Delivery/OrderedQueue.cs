using System.Threading.Channels;
using Njord.Bus.Frames;

namespace Njord.Bus.Delivery;

/// <summary>Keeps every frame, in arrival order (<see cref="DeliveryMode.EveryMessage"/>).</summary>
internal sealed class OrderedQueue : ISubscriptionQueue
{
    private readonly Channel<SubscriptionItem> _items = Channel.CreateUnbounded<SubscriptionItem>(
        new UnboundedChannelOptions { SingleReader = true });

    public void Enqueue(BusFrame frame)
        => _items.Writer.TryWrite(new SubscriptionItem(frame, null));

    public void EnqueueGap(BusGap gap)
        => _items.Writer.TryWrite(new SubscriptionItem(null, gap));

    public bool TryDequeue(out SubscriptionItem item)
        => _items.Reader.TryRead(out item);

    public ValueTask<bool> WaitToDequeueAsync(CancellationToken cancellationToken)
        => _items.Reader.WaitToReadAsync(cancellationToken);

    public void Complete()
        => _items.Writer.TryComplete();
}
