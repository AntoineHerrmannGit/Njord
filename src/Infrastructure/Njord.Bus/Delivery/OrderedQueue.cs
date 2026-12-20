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

    public bool TryDequeue(out BusFrame frame)
        => _frames.Reader.TryRead(out frame!);

    public ValueTask<bool> WaitToDequeueAsync(CancellationToken cancellationToken)
        => _frames.Reader.WaitToReadAsync(cancellationToken);

    public void Complete()
        => _frames.Writer.TryComplete();
}
