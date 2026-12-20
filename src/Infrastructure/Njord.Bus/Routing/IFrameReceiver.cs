using Njord.Bus.Frames;

namespace Njord.Bus.Routing;

/// <summary>The side of a client that receives the frames routed to its subscriptions.</summary>
public interface IFrameReceiver
{
    /// <summary>Delivers <paramref name="frame"/> to the subscription <paramref name="subscriptionId"/>. Never blocks.</summary>
    void Deliver(BusFrame frame, long subscriptionId);
}
