using Njord.Domain.Trading;
using Njord.Execution.Orders;

namespace Njord.Execution.Tests.Orders;

/// <summary>Keeps the events it is told of, and can react to them.</summary>
internal sealed class OrderRecorder : IOrderListener
{
    public List<OrderEvent> Events { get; } = [];

    public IEnumerable<OrderEventKind> Kinds
        => Events.Select(orderEvent => orderEvent.Kind);

    public Action<OrderEvent>? Reaction { get; set; }

    public void OnOrderEvent(in Order order, in OrderEvent orderEvent)
    {
        Events.Add(orderEvent);
        Reaction?.Invoke(orderEvent);
    }
}
