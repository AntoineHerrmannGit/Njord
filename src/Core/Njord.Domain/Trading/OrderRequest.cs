using Njord.Domain.Instruments;
using Njord.Domain.Numerics;

namespace Njord.Domain.Trading;

/// <summary>
/// The terms of an order: what to trade, how much, at which price, for how long. Built by the method named after its
/// type, which asks for the prices this type needs; the terms are checked when the order is submitted.
/// </summary>
public readonly record struct OrderRequest
{
    private OrderRequest(
        InstrumentId instrument, OrderSide side, OrderType type, Quantity quantity, Price limitPrice, Price stopPrice, TimeInForce timeInForce)
    {
        Instrument = instrument;
        Side = side;
        Type = type;
        Quantity = quantity;
        LimitPrice = limitPrice;
        StopPrice = stopPrice;
        TimeInForce = timeInForce;
    }

    /// <summary>The instrument.</summary>
    public InstrumentId Instrument { get; }

    /// <summary>Buy or sell.</summary>
    public OrderSide Side { get; }

    /// <summary>Type of the order.</summary>
    public OrderType Type { get; }

    /// <summary>Total quantity, positive for a buy as for a sale.</summary>
    public Quantity Quantity { get; }

    /// <summary>Worst price accepted; <see cref="Price.Undefined"/> for a market or a stop order.</summary>
    public Price LimitPrice { get; }

    /// <summary>Price that starts the order; <see cref="Price.Undefined"/> for a market or a limit order.</summary>
    public Price StopPrice { get; }

    /// <summary>How long the order stays valid.</summary>
    public TimeInForce TimeInForce { get; }

    /// <summary>True for a limit or a stop-limit order.</summary>
    public bool HasLimit
        => Type is OrderType.Limit or OrderType.StopLimit;

    /// <summary>True for a stop or a stop-limit order.</summary>
    public bool HasStop
        => Type is OrderType.Stop or OrderType.StopLimit;

    /// <summary>True when the order is filled at once or cancelled.</summary>
    public bool IsImmediate
        => TimeInForce is TimeInForce.ImmediateOrCancel or TimeInForce.FillOrKill;

    /// <summary>A market order.</summary>
    public static OrderRequest Market(InstrumentId instrument, OrderSide side, Quantity quantity, TimeInForce timeInForce)
        => new(instrument, side, OrderType.Market, quantity, Price.Undefined, Price.Undefined, timeInForce);

    /// <summary>A limit order.</summary>
    public static OrderRequest Limit(InstrumentId instrument, OrderSide side, Quantity quantity, Price limitPrice, TimeInForce timeInForce)
        => new(instrument, side, OrderType.Limit, quantity, limitPrice, Price.Undefined, timeInForce);

    /// <summary>A stop order.</summary>
    public static OrderRequest Stop(InstrumentId instrument, OrderSide side, Quantity quantity, Price stopPrice, TimeInForce timeInForce)
        => new(instrument, side, OrderType.Stop, quantity, Price.Undefined, stopPrice, timeInForce);

    /// <summary>A stop-limit order.</summary>
    public static OrderRequest StopLimit(
        InstrumentId instrument, OrderSide side, Quantity quantity, Price stopPrice, Price limitPrice, TimeInForce timeInForce)
        => new(instrument, side, OrderType.StopLimit, quantity, limitPrice, stopPrice, timeInForce);

    /// <summary>The same terms with another quantity.</summary>
    public OrderRequest WithQuantity(Quantity quantity)
        => new(Instrument, Side, Type, quantity, LimitPrice, StopPrice, TimeInForce);

    /// <summary>The same terms with another limit price.</summary>
    public OrderRequest WithLimitPrice(Price limitPrice)
        => new(Instrument, Side, Type, Quantity, limitPrice, StopPrice, TimeInForce);

    /// <summary>The same terms with another stop price.</summary>
    public OrderRequest WithStopPrice(Price stopPrice)
        => new(Instrument, Side, Type, Quantity, LimitPrice, stopPrice, TimeInForce);
}
