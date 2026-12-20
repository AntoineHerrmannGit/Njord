using Njord.Bus.Frames;

namespace Njord.Bus.Routing;

/// <summary>
/// Delivers a command or a request to the matching subscription at a given position in the walk, then stops. The
/// walk visits the subscriptions of one routing index always in the same order, so positions are stable.
/// </summary>
internal struct ChosenDeliveryVisitor : IRouteVisitor
{
    private readonly BusFrame _frame;
    private int _remaining;

    /// <summary>Prepares the delivery to the subscription at <paramref name="position"/>, counted from zero.</summary>
    public ChosenDeliveryVisitor(BusFrame frame, int position)
    {
        _frame = frame;
        _remaining = position;
    }

    /// <summary>1 once the chosen subscription received the frame, otherwise 0.</summary>
    public int Delivered { get; private set; }

    public bool Visit(RouteEntry entry)
    {
        if (_remaining > 0)
        {
            _remaining--;
            return true;
        }

        entry.Receiver.Deliver(_frame, entry.Route.Id);
        Delivered = 1;
        return false;
    }
}
