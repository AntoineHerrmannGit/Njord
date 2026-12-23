using Njord.Domain.Calendars;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using Njord.Domain.Trading;
using Njord.Execution.Orders;

namespace Njord.Execution.Simulation;

/// <summary>
/// Stands for the market in a backtest and in simulated trading: compares each piece of execution data with the open
/// orders, and fills, triggers, cancels or expires them. An order only meets data that begins after it arrived, during
/// the sessions of its market and before the end of its validity. For one thread.
/// </summary>
public sealed class SimulatedVenue
{
    private readonly OrderManager _orders;
    private readonly InstrumentSpecTable _specs;
    private readonly TradingSessionSet _sessions;
    private readonly IFillModel _fillModel;
    private readonly ICostModel _costModel;
    private readonly TimeSpanNs _orderDelay;
    private readonly MarketDataType[] _executionData;
    private readonly Timestamp[] _lastTick;
    private readonly List<OrderId> _openOrders = [];
    private readonly List<OrderId> _immediateOrders = [];
    private readonly List<PendingFill> _pendingFills = [];
    private Quantity _availableToBuy;
    private Quantity _availableToSell;

    /// <summary>Creates a venue for the instruments of <paramref name="specs"/>.</summary>
    /// <exception cref="ArgumentException">An instrument has no execution data, or the delay is negative.</exception>
    public SimulatedVenue(
        OrderManager orders,
        InstrumentSpecTable specs,
        TradingSessionSet sessions,
        IFillModel fillModel,
        ICostModel costModel,
        VenueSettings settings)
    {
        ArgumentNullException.ThrowIfNull(specs);
        ArgumentNullException.ThrowIfNull(settings);
        if (settings.OrderDelay < TimeSpanNs.Zero)
        {
            throw new ArgumentException("An order cannot arrive before it is sent.", nameof(settings));
        }

        _executionData = new MarketDataType[specs.Count];
        _lastTick = new Timestamp[specs.Count];
        for (var slot = 0; slot < specs.Count; slot++)
        {
            if (!settings.ExecutionData.TryGetValue(specs[slot].Id, out _executionData[slot]))
            {
                throw new ArgumentException($"No data is chosen to fill the orders of {specs[slot].Id}.", nameof(settings));
            }

            _lastTick[slot] = Timestamp.MinValue;
        }

        _orders = orders;
        _specs = specs;
        _sessions = sessions;
        _fillModel = fillModel;
        _costModel = costModel;
        _orderDelay = settings.OrderDelay;
    }

    #region Market data

    /// <summary>Compares the orders with a bar that just ended.</summary>
    public void OnBar(in Bar bar)
    {
        if (!TryGetExecutionSlot(bar.Instrument, MarketDataType.Bars(bar.Period), out var slot))
        {
            return;
        }

        ref readonly var spec = ref _specs[slot];
        _orders.ExpireUntil(bar.Instrument, bar.Start);
        if (_sessions.IsOpenDuring(spec.Calendar, bar.Start, bar.End))
        {
            var available = _fillModel.QuantityAvailable(in spec, bar.Volume);
            StartMatching(bar.Instrument, available, available);
            foreach (var id in _openOrders)
            {
                // A bar that began before the order arrived may have reached its price before too: it does not count.
                var order = _orders[id];
                if (bar.Start >= ArrivalOf(in order) && bar.Start < order.ExpiresAt)
                {
                    order = Accept(in order);
                    Keep(in order, _fillModel.Match(in order, in spec, in bar));
                }
            }

            FinishMatching(in spec);
        }

        _orders.ExpireUntil(bar.Instrument, bar.End);
    }

    /// <summary>Compares the orders with a trade.</summary>
    public void OnTrade(in Trade trade)
    {
        if (!TryGetExecutionSlot(trade.Instrument, MarketDataType.Trades, out var slot))
        {
            return;
        }

        ref readonly var spec = ref _specs[slot];
        _orders.ExpireUntil(trade.Instrument, trade.ExchangeTime);
        if (!_sessions.IsOpen(spec.Calendar, trade.ExchangeTime))
        {
            return;
        }

        var available = _fillModel.QuantityAvailable(in spec, trade.Size);
        StartMatching(trade.Instrument, available, available);
        foreach (var id in _openOrders)
        {
            var order = _orders[id];
            if (trade.ExchangeTime > ArrivalOf(in order))
            {
                order = Accept(in order);
                Keep(in order, _fillModel.Match(in order, in spec, in trade, IsResting(in order, slot)));
            }
        }

        _lastTick[slot] = trade.ExchangeTime;
        FinishMatching(in spec);
    }

    /// <summary>Compares the orders with a quote.</summary>
    public void OnQuote(in Quote quote)
    {
        if (!TryGetExecutionSlot(quote.Instrument, MarketDataType.Quotes, out var slot))
        {
            return;
        }

        ref readonly var spec = ref _specs[slot];
        _orders.ExpireUntil(quote.Instrument, quote.ExchangeTime);
        if (!_sessions.IsOpen(spec.Calendar, quote.ExchangeTime))
        {
            return;
        }

        StartMatching(quote.Instrument, _fillModel.QuantityAvailable(in spec, quote.AskSize), _fillModel.QuantityAvailable(in spec, quote.BidSize));
        foreach (var id in _openOrders)
        {
            var order = _orders[id];
            if (quote.ExchangeTime > ArrivalOf(in order))
            {
                order = Accept(in order);
                Keep(in order, _fillModel.Match(in order, in spec, in quote, IsResting(in order, slot)));
            }
        }

        _lastTick[slot] = quote.ExchangeTime;
        FinishMatching(in spec);
    }

    private bool TryGetExecutionSlot(InstrumentId instrument, MarketDataType type, out int slot)
        => _specs.TryGetSlot(instrument, out slot) && _executionData[slot] == type;

    #endregion

    #region End of a session

    /// <summary>
    /// Expires the orders that end with the session closing at <paramref name="close"/>. When a bar is still under way
    /// at the close, such as a daily bar, its orders wait for it.
    /// </summary>
    public void OnSessionClosed(TradingCalendarId calendar, Timestamp close)
    {
        for (var slot = 0; slot < _specs.Count; slot++)
        {
            ref readonly var spec = ref _specs[slot];
            if (spec.Calendar != calendar)
            {
                continue;
            }

            var period = _executionData[slot].BarPeriod;
            var comparedUntil = period is null
                ? close
                : new Timestamp(close.Nanoseconds - (close.Nanoseconds % period.Value.Length.Nanoseconds));
            _orders.ExpireUntil(spec.Id, comparedUntil);
        }
    }

    #endregion

    #region Matching

    private void StartMatching(InstrumentId instrument, Quantity availableToBuy, Quantity availableToSell)
    {
        _orders.CopyOpenOrders(instrument, _openOrders);
        _immediateOrders.Clear();
        _pendingFills.Clear();
        _availableToBuy = availableToBuy;
        _availableToSell = availableToSell;
    }

    private Timestamp ArrivalOf(in Order order)
        => order.TermsSince + _orderDelay;

    /// <summary>True when the order was already there for the previous trade or quote.</summary>
    private bool IsResting(in Order order, int slot)
        => _lastTick[slot] > ArrivalOf(in order);

    private Order Accept(in Order order)
    {
        if (order.Status == OrderStatus.Submitted)
        {
            _orders.Accept(order.Id);
        }

        return _orders[order.Id];
    }

    private void Keep(in Order order, FillDecision decision)
    {
        // The listener may have cancelled the order when it was accepted.
        if (!order.IsOpen)
        {
            return;
        }

        if (order.Request.IsImmediate)
        {
            _immediateOrders.Add(order.Id);
        }

        if (decision.Triggers || decision.Fills)
        {
            _pendingFills.Add(new PendingFill(order.Id, order.TermsSince, decision));
        }
    }

    private void FinishMatching(in InstrumentSpec spec)
    {
        // Each fill is told at once, so the strategy can cancel an order before its turn: a target after its stop.
        _pendingFills.Sort();
        foreach (var pending in _pendingFills)
        {
            if (pending.Decision.Triggers && IsUnchanged(in pending))
            {
                _orders.Trigger(pending.Order);
            }

            if (pending.Decision.Fills && IsUnchanged(in pending))
            {
                Fill(in spec, pending.Order, pending.Decision);
            }
        }

        foreach (var id in _immediateOrders)
        {
            if (_orders[id].IsOpen)
            {
                _orders.Cancel(id);
            }
        }
    }

    private bool IsUnchanged(in PendingFill pending)
    {
        var order = _orders[pending.Order];
        return order.IsOpen && order.TermsSince == pending.TermsSince;
    }

    private void Fill(in InstrumentSpec spec, OrderId id, FillDecision decision)
    {
        var order = _orders[id];
        var request = order.Request;
        if (request.IsImmediate && decision.Moment != FillMoment.Open)
        {
            return;
        }

        var available = request.Side == OrderSide.Buy ? _availableToBuy : _availableToSell;
        var quantity = Quantity.Min(order.RemainingQuantity, available);
        var isKilled = request.TimeInForce == TimeInForce.FillOrKill && quantity < order.RemainingQuantity;
        if (!quantity.IsPositive || isKilled)
        {
            return;
        }

        if (request.Side == OrderSide.Buy)
        {
            _availableToBuy -= quantity;
        }
        else
        {
            _availableToSell -= quantity;
        }

        var fees = _costModel.FeesOf(in order, in spec, quantity, decision.Price);
        _orders.Fill(id, quantity, decision.Price, fees);
    }

    #endregion
}
