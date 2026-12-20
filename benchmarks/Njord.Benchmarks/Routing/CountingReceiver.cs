using Njord.Bus.Frames;
using Njord.Bus.Routing;

namespace Njord.Benchmarks.Routing;

/// <summary>A client that only counts the frames routed to it, so that a measure sees the routing alone.</summary>
internal sealed class CountingReceiver : IFrameReceiver
{
    public long Delivered { get; private set; }

    public void Deliver(BusFrame frame, long subscriptionId)
    {
        Delivered++;
    }
}
