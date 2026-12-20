using System.Threading.Channels;
using Njord.Bus.Frames;

namespace Njord.Bus.Delivery;

/// <summary>Keeps every frame, in arrival order (<see cref="DeliveryMode.EveryMessage"/>).</summary>
internal sealed class OrderedQueue : ISubscriptionQueue
{
    private readonly Channel<BusFrame> _frames = Channel.CreateUnbounded<BusFrame>(
        new UnboundedChannelOptions { SingleReader = true });

    public void Enqueue(BusFrame frame)
        => _frames.Writer.TryWrite(frame);

    public ValueTask<BusFrame> DequeueAsync(CancellationToken cancellationToken)
        => _frames.Reader.ReadAsync(cancellationToken);
}
