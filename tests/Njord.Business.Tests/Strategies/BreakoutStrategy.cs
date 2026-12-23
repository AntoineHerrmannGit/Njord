using Njord.Domain.Currencies;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Numerics;
using Njord.Domain.Trading;
using Njord.Strategies;
using Njord.Strategies.Parameters;

namespace Njord.Business.Tests.Strategies;

/// <summary>
/// A strategy as its author writes it: buys when the close exceeds the highest close of the last bars, with a stop
/// below, and leaves when the trend is over.
/// </summary>
public sealed class BreakoutStrategy : Strategy
{
    private readonly Queue<Price> _closes = new();
    private StrategyInstrument _share = null!;

    [Parameter(Description = "The share traded.")]
    public required NjordSymbol Symbol { get; init; }

    [Parameter(Description = "Number of bars of the range.", Minimum = 2)]
    public int Length { get; init; } = 3;

    [Parameter(Description = "Part of the portfolio invested.", Minimum = 0.01, Maximum = 1)]
    public decimal Invested { get; init; } = 0.5m;

    [Parameter(Description = "Loss accepted, as a part of the price.", Minimum = 0.001, Maximum = 0.5)]
    public double Risk { get; init; } = 0.05;

    protected override void OnStarted()
        => _share = InstrumentOf(Symbol);

    protected override void OnBar(in Bar bar)
    {
        var isReady = _closes.Count == Length;
        if (isReady && PositionOn(_share.Id).IsFlat && bar.Close > _closes.Max())
        {
            Enter(bar.Close);
        }
        else if (isReady && PositionOn(_share.Id).IsLong && bar.Close < _closes.Min())
        {
            Log($"Trend over at {bar.Close}.");
            ClosePosition(_share.Id);
        }

        _closes.Enqueue(bar.Close);
        if (_closes.Count > Length)
        {
            _closes.Dequeue();
        }
    }

    protected override void OnOrderEvent(in Order order, in OrderEvent orderEvent)
    {
        if (orderEvent.Kind == OrderEventKind.Filled && order.Request.Side == OrderSide.Buy)
        {
            var stop = Price.FromDouble(orderEvent.Price.ToDouble() * (1d - Risk));
            SellStop(_share.Id, orderEvent.Quantity, _share.RoundDown(stop), TimeInForce.GoodTillCancelled);
        }
    }

    private void Enter(Price price)
    {
        Money? total = Portfolio.TotalValue;
        if (total is null)
        {
            Warn("The portfolio has no reliable value: no order.");
            return;
        }

        var quantity = Quantity.FromDecimal(decimal.Floor(total.Value.Amount * Invested / price.ToDecimal()));
        Buy(_share.Id, _share.RoundToLots(quantity));
    }
}
