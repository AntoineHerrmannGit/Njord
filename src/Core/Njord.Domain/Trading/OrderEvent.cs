using Njord.Domain.Numerics;
using Njord.Domain.Time;

namespace Njord.Domain.Trading;

/// <summary>
/// A fact about an order, never changed once written: the state of an order is what its events made of it (ADR-015).
/// Built by the method named after its kind; the fields that do not concern this kind are empty.
/// </summary>
public readonly record struct OrderEvent
{
    private OrderEvent(OrderId order, OrderEventKind kind, Timestamp time)
    {
        Order = order;
        Kind = kind;
        Time = time;
        ExpiresAt = Timestamp.MaxValue;
        Price = Price.Undefined;
    }

    /// <summary>The order.</summary>
    public OrderId Order { get; }

    /// <summary>What happened.</summary>
    public OrderEventKind Kind { get; }

    /// <summary>When it happened.</summary>
    public Timestamp Time { get; }

    /// <summary>The terms of the order, when submitted or amended.</summary>
    public OrderRequest Request { get; private init; }

    /// <summary>End of the validity of the order, excluded, when submitted.</summary>
    public Timestamp ExpiresAt { get; private init; }

    /// <summary>Quantity of a fill.</summary>
    public Quantity Quantity { get; private init; }

    /// <summary>Price of a fill.</summary>
    public Price Price { get; private init; }

    /// <summary>Fees and taxes of a fill, in the currency of the instrument.</summary>
    public decimal Fees { get; private init; }

    /// <summary>Why the order was rejected.</summary>
    public OrderRejectionReason Reason { get; private init; }

    /// <summary>The order was sent, valid until <paramref name="expiresAt"/> excluded.</summary>
    public static OrderEvent Submitted(OrderId order, Timestamp time, in OrderRequest request, Timestamp expiresAt)
        => new(order, OrderEventKind.Submitted, time) { Request = request, ExpiresAt = expiresAt };

    /// <summary>The order was refused.</summary>
    public static OrderEvent Rejected(OrderId order, Timestamp time, OrderRejectionReason reason)
        => new(order, OrderEventKind.Rejected, time) { Reason = reason };

    /// <summary>The venue took the order.</summary>
    public static OrderEvent Accepted(OrderId order, Timestamp time)
        => new(order, OrderEventKind.Accepted, time);

    /// <summary>The market reached the stop price.</summary>
    public static OrderEvent Triggered(OrderId order, Timestamp time)
        => new(order, OrderEventKind.Triggered, time);

    /// <summary>
    /// The order was filled for <paramref name="quantity"/> at <paramref name="price"/>, which cost
    /// <paramref name="fees"/> in the currency of the instrument.
    /// </summary>
    public static OrderEvent Filled(OrderId order, Timestamp time, Quantity quantity, Price price, decimal fees)
        => new(order, OrderEventKind.Filled, time) { Quantity = quantity, Price = price, Fees = fees };

    /// <summary>The terms of the order are now <paramref name="request"/>.</summary>
    public static OrderEvent Amended(OrderId order, Timestamp time, in OrderRequest request)
        => new(order, OrderEventKind.Amended, time) { Request = request };

    /// <summary>What was left of the order was cancelled.</summary>
    public static OrderEvent Cancelled(OrderId order, Timestamp time)
        => new(order, OrderEventKind.Cancelled, time);

    /// <summary>What was left of the order ended with its validity.</summary>
    public static OrderEvent Expired(OrderId order, Timestamp time)
        => new(order, OrderEventKind.Expired, time);
}
