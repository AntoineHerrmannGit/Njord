using Njord.Bus.Frames;
using Njord.Bus.Routing;

namespace Njord.Bus.Tests.Samples;

/// <summary>A client side that records, in order, the subscriptions the router delivered frames to.</summary>
internal sealed class RecordingReceiver : IFrameReceiver
{
    private readonly List<long> _deliveries = [];

    public IReadOnlyList<long> Deliveries
        => _deliveries;

    public void Deliver(BusFrame frame, long subscriptionId)
        => _deliveries.Add(subscriptionId);

    public void Clear()
        => _deliveries.Clear();
}
