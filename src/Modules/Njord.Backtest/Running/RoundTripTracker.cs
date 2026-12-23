using Njord.Backtest.Results;
using Njord.Domain.Currencies;
using Njord.Domain.Instruments;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using Njord.Domain.Trading;
using Njord.Portfolio;

namespace Njord.Backtest.Running;

/// <summary>Finds the round trips by looking at each position after it may have changed.</summary>
internal sealed class RoundTripTracker
{
    private readonly IPortfolioView _portfolio;
    private readonly Dictionary<InstrumentId, OpenRoundTrip> _open = [];
    private readonly Dictionary<InstrumentId, decimal> _lastProfit = [];
    private readonly List<RoundTrip> _closed = [];

    /// <summary>Creates a tracker of a portfolio that holds nothing yet.</summary>
    public RoundTripTracker(IPortfolioView portfolio)
        => _portfolio = portfolio;

    /// <summary>The round trips over, in the order they ended.</summary>
    public IReadOnlyList<RoundTrip> Closed
        => _closed;

    /// <summary>Looks at the position on <paramref name="instrument"/>, that just changed.</summary>
    public void Update(InstrumentId instrument, Timestamp time)
    {
        var position = _portfolio.PositionOn(instrument);
        var profit = position.RealizedPnl + position.Income - position.Fees;
        var profitBefore = _lastProfit.GetValueOrDefault(instrument);
        _lastProfit[instrument] = profit;

        var side = position.Quantity > Quantity.Zero ? OrderSide.Buy : OrderSide.Sell;
        if (_open.TryGetValue(instrument, out var trip) && (!position.IsOpen || side != trip.Side))
        {
            Close(position, trip, profit - trip.ProfitBefore, time);

            // The fees of an order that changes the side of a position go to the round trip it ends.
            profitBefore = profit;
        }

        if (position.IsOpen && !_open.ContainsKey(instrument))
        {
            _open.Add(instrument, new OpenRoundTrip(side, time, profitBefore));
        }
    }

    private void Close(Position position, OpenRoundTrip trip, decimal amount, Timestamp time)
    {
        var profit = new Money(amount, position.Currency);
        decimal? profitInBase = _portfolio.TryConvertToBase(profit, out var converted) ? converted.Amount : null;
        _closed.Add(new RoundTrip(position.Instrument, trip.Side, trip.OpenedAt, time, profit, profitInBase));
        _open.Remove(position.Instrument);
    }
}
