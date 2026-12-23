using Njord.Domain.CorporateActions;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;
using Njord.Domain.Trading;
using Njord.Strategies.Bricks.Conditions;
using Njord.Strategies.Indicators;

namespace Njord.Strategies.Bricks.Trading;

/// <summary>Trades one instrument as its bricks tell.</summary>
internal sealed class BrickTrader
{
    private readonly IStrategyContext _context;
    private readonly BrickSite _site;
    private readonly BrickPlan _plan;
    private readonly BarSelection _bars;
    private readonly BrickOrders _orders;
    private readonly PositionProtection _protection;

    /// <summary>The market orders sent and not yet over: nothing is decided until they are.</summary>
    private readonly List<OrderId> _pending = [];

    /// <summary>True from the order that closes the position until it is closed, or until this order is over.</summary>
    private bool _isLeaving;
    private Price _lastClose = Price.Undefined;

    public BrickTrader(IStrategyContext context, BrickSite site, BrickPlan plan)
    {
        _context = context;
        _site = site;
        _plan = plan;
        _bars = new BarSelection(site.Instrument, plan.Period, "The strategy");
        _orders = new BrickOrders(context, site.Instrument);
        _protection = new PositionProtection(context, site, plan, _orders);
    }

    private HeldPosition Position
        => _site.Position;

    #region Decision at the end of a bar

    public void OnBar(in Bar bar)
    {
        if (!_bars.Contains(in bar))
        {
            return;
        }

        _lastClose = bar.Close;
        Position.Count(in bar);
        _site.Update(in bar);
        if (!_site.IsReady || IsWaiting())
        {
            return;
        }

        _isLeaving = false;
        var entry = FindEntry();
        if (Position.IsFlat)
        {
            if (entry is not null)
            {
                Enter(entry);
            }

            return;
        }

        var reason = FindMet(Position.IsLong ? _plan.LongExits : _plan.ShortExits);
        if (reason is not null)
        {
            Leave(reason);
            return;
        }

        if (entry is not null && (entry.Side == OrderSide.Buy) != Position.IsLong)
        {
            Leave(entry.Reason);
            Enter(entry);
            return;
        }

        _protection.Trail();
        _protection.Place();
    }

    /// <summary>The entry the signals ask for; null when there is none, or when they contradict each other.</summary>
    private EntrySignal? FindEntry()
    {
        var buy = FindMet(_plan.BuySignals);
        var sell = FindMet(_plan.ShortSignals);
        var isContradictory = buy is not null && sell is not null;
        if (isContradictory || !_plan.Filters.All(filter => filter.IsMet))
        {
            return null;
        }

        if (buy is not null)
        {
            return new EntrySignal(OrderSide.Buy, buy);
        }

        return sell is null ? null : new EntrySignal(OrderSide.Sell, sell);
    }

    private static Condition? FindMet(IReadOnlyList<Condition> conditions)
        => conditions.FirstOrDefault(condition => condition.IsMet);

    /// <summary>True while a market order is not over, for example until the next opening.</summary>
    private bool IsWaiting()
    {
        _pending.RemoveAll(id => !_context.OrderOf(id).IsOpen);
        return _pending.Count > 0;
    }

    #endregion

    #region Orders

    private void Enter(EntrySignal entry)
    {
        var wished = _plan.Size.QuantityAt(_lastClose);
        if (wished is null || !double.IsFinite(wished.Value))
        {
            Write(StrategyLogLevel.Warning, $"{entry.Reason}, but the quantity cannot be computed: a price or an exchange rate is missing.");
            return;
        }

        var quantity = _site.Instrument.RoundToLots(Quantity.FromDouble(wished.Value));
        if (!quantity.IsPositive)
        {
            Write(StrategyLogLevel.Information, $"{entry.Reason}, but the quantity is below one lot.");
            return;
        }

        var action = entry.Side == OrderSide.Buy ? "buys" : "sells short";
        Write(StrategyLogLevel.Information, $"{action} {quantity}, {entry.Reason}.");
        SendMarketOrder(entry.Side, quantity);
    }

    private void Leave(Condition reason)
    {
        Write(StrategyLogLevel.Information, $"leaves, {reason}.");
        _isLeaving = true;
        _protection.Withdraw();
        SendMarketOrder(Position.IsLong ? OrderSide.Sell : OrderSide.Buy, Quantity.Abs(Position.Quantity));
    }

    private void SendMarketOrder(OrderSide side, Quantity quantity)
        => _pending.Add(_orders.Send(OrderRequest.Market(_site.Instrument.Id, side, quantity, TimeInForce.Day)));

    private void Write(StrategyLogLevel level, string message)
        => _context.Log.Write(level, $"{_site.Instrument.Symbol}: {message}");

    #endregion

    #region Position

    /// <summary>A fill changes the position, whoever sent the order: the author of the strategy may trade too.</summary>
    public void OnOrderEvent(in Order order, in OrderEvent orderEvent)
    {
        if (order.Request.Instrument != _site.Instrument.Id)
        {
            return;
        }

        _orders.OnOrderEvent(in order);
        if (orderEvent.Kind == OrderEventKind.Filled)
        {
            ReadPosition(orderEvent.Price);
        }
    }

    /// <summary>Reads the position again after something else than an order: an expiry, shares received.</summary>
    public void ReadPosition()
        => ReadPosition(_lastClose);

    public void OnCorporateAction(CorporateAction action)
    {
        var isRestated = action.Instrument == _site.Instrument.Id && action.IsCapitalChange && _lastClose.IsDefined;
        if (!isRestated)
        {
            ReadPosition();
            return;
        }

        if (!action.TryGetPriceFactor(AdjustmentPrices.FromClose(_lastClose), out var priceFactor))
        {
            ReadPosition();
            if (!Position.IsFlat)
            {
                Write(StrategyLogLevel.Warning, $"the stop and the target do not take this event into account: {action}.");
            }

            return;
        }

        _lastClose = Price.FromDouble(_lastClose.ToDouble() * (double)priceFactor);
        Position.Rescale((double)priceFactor, _site.Portfolio.PositionOn(_site.Instrument.Id).Quantity);
        _protection.Rescale((double)priceFactor);
        RescalePendingOrders(action.VolumeFactor);
        if (!Position.IsFlat && !_isLeaving)
        {
            _protection.Place();
        }
    }

    private void ReadPosition(Price price)
    {
        var held = _site.Portfolio.PositionOn(_site.Instrument.Id).Quantity;
        if (held == Position.Quantity)
        {
            return;
        }

        var isIncreased = Position.ChangeTo(held, price);
        if (Position.IsFlat)
        {
            _isLeaving = false;
            _protection.Withdraw();
            return;
        }

        if (isIncreased)
        {
            _isLeaving = false;
            _protection.Start();
            _protection.Trail();
        }

        if (!_isLeaving)
        {
            _protection.Place();
        }
    }

    /// <summary>An order that waits for the opening was sent for the shares of before.</summary>
    private void RescalePendingOrders(decimal volumeFactor)
    {
        foreach (var id in _pending)
        {
            var order = _context.OrderOf(id);
            if (!order.IsOpen)
            {
                continue;
            }

            var quantity = _site.Instrument.RoundToLots(Quantity.FromDecimal(order.Request.Quantity.ToDecimal() * volumeFactor));
            if (quantity.IsPositive)
            {
                _context.Amend(id, new OrderAmendment(quantity));
            }
            else
            {
                _context.Cancel(id);
            }
        }
    }

    #endregion
}
