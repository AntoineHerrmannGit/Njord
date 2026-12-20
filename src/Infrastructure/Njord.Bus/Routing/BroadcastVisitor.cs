using Njord.Bus.Frames;

namespace Njord.Bus.Routing;

/// <summary>Delivers a frame to every matching subscription: events and replies.</summary>
internal struct BroadcastVisitor : IRouteVisitor
{
    private readonly BusFrame _frame;

    public BroadcastVisitor(BusFrame frame)
    {
        _frame = frame;
    }

    /// <summary>How many subscriptions received the frame.</summary>
    public int Delivered { get; private set; }

    public bool Visit(RouteEntry entry)
    {
        entry.Receiver.Deliver(_frame, entry.Route.Id);
        Delivered++;
        return true;
    }
}
