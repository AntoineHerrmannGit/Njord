using Njord.Domain.Instruments;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using Njord.Domain.Trading;

namespace Njord.Execution.Orders;

/// <summary>
/// Keeps the orders of a session and is the only one to change them: the strategy submits, amends and cancels; the
/// venue accepts, triggers, fills and expires. Each change is an event, applied to the order, then told to the listener,
/// which can safely submit or cancel orders in turn. For one thread.
/// </summary>
public sealed class OrderManager
{
    private readonly IClock _clock;
    private readonly OrderChecker _checker;
    private readonly IOrderListener _listener;
    private readonly List<Order> _orders = [];
    private readonly Dictionary<InstrumentId, List<OrderId>> _openOrders = [];

    /// <summary>Creates a manager without order.</summary>
    public OrderManager(IClock clock, OrderChecker checker, IOrderListener listener)
    {
        _clock = clock;
        _checker = checker;
        _listener = listener;
    }

    #region Requests of the strategy

    /// <summary>
    /// Submits an order. It is rejected at once when its terms are wrong: the listener is told, and the order says why.
    /// </summary>
    public OrderId Submit(in OrderRequest request)
    {
        var now = _clock.Now;
        var id = new OrderId(_orders.Count + 1);
        var reason = _checker.Check(in request, now);
        var expiresAt = reason == OrderRejectionReason.None ? _checker.ExpiryOf(in request, now) : now;

        var submission = OrderEvent.Submitted(id, now, in request, expiresAt);
        var submitted = Order.From(in submission);
        if (reason != OrderRejectionReason.None)
        {
            // The rejection is recorded before the listener hears of the order, so that it cannot act on it meanwhile.
            var rejection = OrderEvent.Rejected(id, now, reason);
            var rejected = submitted.After(in rejection);
            _orders.Add(rejected);
            _listener.OnOrderEvent(in submitted, in submission);
            _listener.OnOrderEvent(in rejected, in rejection);
            return id;
        }

        _orders.Add(submitted);
        if (!_openOrders.TryGetValue(request.Instrument, out var openOrders))
        {
            openOrders = [];
            _openOrders.Add(request.Instrument, openOrders);
        }

        openOrders.Add(id);
        _listener.OnOrderEvent(in submitted, in submission);
        return id;
    }

    /// <summary>Changes an open order; its validity stays the same.</summary>
    /// <returns><see cref="OrderRejectionReason.None"/> when done; otherwise why the order stays as it was.</returns>
    public OrderRejectionReason Amend(OrderId id, in OrderAmendment amendment)
    {
        var reason = CheckIsOpen(id);
        if (reason != OrderRejectionReason.None)
        {
            return reason;
        }

        var order = this[id];
        var now = _clock.Now;
        var amended = amendment.ApplyTo(order.Request);
        reason = _checker.Check(in amended, now);
        if (reason != OrderRejectionReason.None)
        {
            return reason;
        }

        if (amended.Quantity <= order.FilledQuantity)
        {
            return OrderRejectionReason.QuantityAlreadyFilled;
        }

        if (order.IsTriggered && amended.StopPrice != order.Request.StopPrice)
        {
            return OrderRejectionReason.StopAlreadyTriggered;
        }

        Apply(OrderEvent.Amended(id, now, in amended));
        return OrderRejectionReason.None;
    }

    /// <summary>Cancels what is left of an open order.</summary>
    /// <returns><see cref="OrderRejectionReason.None"/> when done; otherwise why there is nothing to cancel.</returns>
    public OrderRejectionReason Cancel(OrderId id)
    {
        var reason = CheckIsOpen(id);
        if (reason == OrderRejectionReason.None)
        {
            Apply(OrderEvent.Cancelled(id, _clock.Now));
        }

        return reason;
    }

    /// <summary>Cancels every open order of <paramref name="instrument"/>, e.g. because it expires or is split.</summary>
    public void CancelAll(InstrumentId instrument)
    {
        // The list shrinks as orders are cancelled, and a listener may submit others: it is copied first.
        if (!_openOrders.TryGetValue(instrument, out var openOrders))
        {
            return;
        }

        foreach (var id in openOrders.ToArray())
        {
            if (this[id].IsOpen)
            {
                Cancel(id);
            }
        }
    }

    private OrderRejectionReason CheckIsOpen(OrderId id)
    {
        if (id.Value < 1 || id.Value > _orders.Count)
        {
            return OrderRejectionReason.UnknownOrder;
        }

        return this[id].IsOpen ? OrderRejectionReason.None : OrderRejectionReason.OrderIsOver;
    }

    #endregion

    #region Reports of the venue

    /// <summary>The venue took the order.</summary>
    public void Accept(OrderId id)
        => Apply(OrderEvent.Accepted(id, _clock.Now));

    /// <summary>The market reached the stop price of the order.</summary>
    public void Trigger(OrderId id)
        => Apply(OrderEvent.Triggered(id, _clock.Now));

    /// <summary>
    /// The order was filled for <paramref name="quantity"/> at <paramref name="price"/>, which cost
    /// <paramref name="fees"/> in the currency of the instrument.
    /// </summary>
    public void Fill(OrderId id, Quantity quantity, Price price, decimal fees)
        => Apply(OrderEvent.Filled(id, _clock.Now, quantity, price, fees));

    /// <summary>
    /// Expires the open orders of <paramref name="instrument"/> whose validity ended at or before <paramref name="time"/>:
    /// the instant up to which the venue has compared them with the market.
    /// </summary>
    public void ExpireUntil(InstrumentId instrument, Timestamp time)
    {
        // The list shrinks as orders expire, and a listener may submit others: it is copied first.
        if (!_openOrders.TryGetValue(instrument, out var openOrders) || !openOrders.Exists(id => this[id].ExpiresAt <= time))
        {
            return;
        }

        foreach (var id in openOrders.ToArray())
        {
            if (this[id].IsOpen && this[id].ExpiresAt <= time)
            {
                Apply(OrderEvent.Expired(id, _clock.Now));
            }
        }
    }

    #endregion

    #region Reading the orders

    /// <summary>Number of orders submitted since the start, rejected ones included.</summary>
    public int Count
        => _orders.Count;

    /// <summary>The current state of an order.</summary>
    /// <exception cref="ArgumentOutOfRangeException">There is no such order.</exception>
    public Order this[OrderId id]
        => _orders[checked((int)(id.Value - 1))];

    /// <summary>
    /// Replaces the content of <paramref name="destination"/> by the open orders of <paramref name="instrument"/>, the
    /// oldest first. A copy, because filling an order changes the open orders.
    /// </summary>
    public void CopyOpenOrders(InstrumentId instrument, List<OrderId> destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        destination.Clear();
        if (_openOrders.TryGetValue(instrument, out var openOrders))
        {
            destination.AddRange(openOrders);
        }
    }

    #endregion

    private void Apply(in OrderEvent orderEvent)
    {
        var order = this[orderEvent.Order].After(in orderEvent);
        _orders[(int)(order.Id.Value - 1)] = order;
        if (!order.IsOpen)
        {
            _openOrders[order.Request.Instrument].Remove(order.Id);
        }

        _listener.OnOrderEvent(in order, in orderEvent);
    }
}
