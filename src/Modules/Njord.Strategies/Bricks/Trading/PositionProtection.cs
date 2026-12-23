using Njord.Domain.Numerics;

namespace Njord.Strategies.Bricks.Trading;

/// <summary>
/// The stop and the target of a position: computes their prices, and keeps the orders in the market in step with them
/// and with the quantity held.
/// </summary>
internal sealed class PositionProtection
{
    private readonly IStrategyContext _context;
    private readonly BrickSite _site;
    private readonly BrickPlan _plan;
    private readonly RestingOrder _stop;
    private readonly RestingOrder _target;

    /// <summary>Not a number when there is none.</summary>
    private double _stopPrice = double.NaN;
    private double _targetPrice = double.NaN;

    public PositionProtection(IStrategyContext context, BrickSite site, BrickPlan plan, BrickOrders orders)
    {
        _context = context;
        _site = site;
        _plan = plan;
        _stop = new RestingOrder(context, orders, site.Instrument.Id, isStop: true);
        _target = new RestingOrder(context, orders, site.Instrument.Id, isStop: false);
    }

    private HeldPosition Position
        => _site.Position;

    /// <summary>1 when the profit is above the entry price, -1 when it is below.</summary>
    private double ProfitSide
        => Position.IsLong ? 1d : -1d;

    /// <summary>The position was entered or increased: computes the prices from its entry price.</summary>
    public void Start()
    {
        _stopPrice = double.NaN;
        _targetPrice = double.NaN;
        if (!Position.EntryPrice.IsDefined)
        {
            return;
        }

        var entry = Position.EntryPrice.ToDouble();
        Position.InitialRisk = _site.StopDistanceAt(entry);
        _stopPrice = entry - (ProfitSide * Position.InitialRisk);
        if (_plan.Target is not null)
        {
            _targetPrice = entry + (ProfitSide * _plan.Target.At(entry));
        }

        if (_stopPrice <= 0d)
        {
            _context.Log.Write(StrategyLogLevel.Warning, $"{_site.Instrument.Symbol}: the stop is further than the price itself, there is none.");
        }
    }

    /// <summary>Moves the stop after the best price, only closer.</summary>
    public void Trail()
    {
        if (_plan.TrailingStop is null || !Position.BestPrice.IsDefined)
        {
            return;
        }

        var best = Position.BestPrice.ToDouble();
        var candidate = best - (ProfitSide * _plan.TrailingStop.At(best));
        _stopPrice = Position.IsLong ? Math.Max(_stopPrice, candidate) : Math.Min(_stopPrice, candidate);
    }

    /// <summary>Restates the prices after a change of capital: orders in the market are never adjusted by themselves.</summary>
    public void Rescale(double priceFactor)
    {
        _stopPrice *= priceFactor;
        _targetPrice *= priceFactor;
    }

    /// <summary>Puts the orders in step with the prices and the quantity held.</summary>
    public void Place()
    {
        var instrument = _site.Instrument;
        if (_stopPrice > 0d)
        {
            var price = Price.FromDouble(_stopPrice);
            _stop.Place(Position.Quantity, Position.IsLong ? instrument.RoundDown(price) : instrument.RoundUp(price));
        }

        // The stop may have been filled at once: nothing is left to sell at the target.
        if (_targetPrice > 0d && !Position.IsFlat)
        {
            var price = Price.FromDouble(_targetPrice);
            _target.Place(Position.Quantity, Position.IsLong ? instrument.RoundUp(price) : instrument.RoundDown(price));
        }
    }

    /// <summary>Takes the orders out of the market.</summary>
    public void Withdraw()
    {
        _stop.Withdraw();
        _target.Withdraw();
    }
}
