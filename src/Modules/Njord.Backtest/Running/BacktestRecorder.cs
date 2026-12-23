using Njord.Backtest.Results;
using Njord.Domain.CorporateActions;
using Njord.Domain.Currencies;
using Njord.Domain.Instruments;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using Njord.Domain.Trading;
using Njord.Execution.Orders;
using Njord.Portfolio;
using Njord.Portfolio.Derivatives;

namespace Njord.Backtest.Running;

/// <summary>Keeps what happens during a backtest: the journal, the round trips and the value of each day.</summary>
internal sealed class BacktestRecorder : IOrderListener, IDerivativeListener
{
    private readonly IPortfolioView _portfolio;
    private readonly IClock _clock;
    private readonly RoundTripTracker _roundTrips;
    private readonly List<JournalEntry> _journal = [];
    private readonly List<EquityPoint> _equity = [];
    private readonly Dictionary<InstrumentId, decimal> _feesByInstrument = [];
    private decimal _tradedValue;
    private decimal _fees;

    /// <summary>Creates a recorder that has seen nothing.</summary>
    public BacktestRecorder(IPortfolioView portfolio, IClock clock)
    {
        _portfolio = portfolio;
        _clock = clock;
        _roundTrips = new RoundTripTracker(portfolio);
    }

    /// <summary>Everything that happened, in order.</summary>
    public IReadOnlyList<JournalEntry> Journal
        => _journal;

    /// <summary>The value of each day.</summary>
    public IReadOnlyList<EquityPoint> Equity
        => _equity;

    /// <summary>The positions closed.</summary>
    public IReadOnlyList<RoundTrip> RoundTrips
        => _roundTrips.Closed;

    /// <inheritdoc />
    public void OnOrderEvent(in Order order, in OrderEvent orderEvent)
    {
        _journal.Add(JournalEntry.Of(in order, in orderEvent));
        if (orderEvent.Kind != OrderEventKind.Filled)
        {
            return;
        }

        var position = _portfolio.PositionOn(order.Request.Instrument);
        _tradedValue += InBase(new Money(Math.Abs(position.AmountOf(orderEvent.Quantity, orderEvent.Price.ToDecimal())), position.Currency));
        AddFeesOf(position);
        _roundTrips.Update(position.Instrument, orderEvent.Time);
    }

    /// <inheritdoc />
    public void OnDerivativeEvent(in DerivativeEvent derivativeEvent)
    {
        _journal.Add(JournalEntry.Of(_clock.Now, in derivativeEvent));
        AddFeesOf(_portfolio.PositionOn(derivativeEvent.Instrument));
        _roundTrips.Update(derivativeEvent.Instrument, _clock.Now);
        if (derivativeEvent.Delivered != Quantity.Zero)
        {
            _roundTrips.Update(derivativeEvent.Underlying, _clock.Now);
        }
    }

    /// <summary><paramref name="action"/> was applied to a position of <paramref name="held"/>; nothing is kept without position.</summary>
    public void OnCorporateAction(CorporateAction action, Quantity held)
    {
        if (held == Quantity.Zero)
        {
            return;
        }

        _journal.Add(JournalEntry.Of(_clock.Now, action, held));

        // Another instrument may have been received.
        foreach (var position in _portfolio.Positions.ToList())
        {
            _roundTrips.Update(position.Instrument, _clock.Now);
        }
    }

    /// <summary>Values the portfolio at the end of <paramref name="day"/>.</summary>
    public void EndDay(DateOnly day)
    {
        var valuation = _portfolio.Value();
        var gross = 0m;
        var net = 0m;
        foreach (var position in _portfolio.Positions)
        {
            var marketValue = InBase(new Money(position.MarketValue, position.Currency));
            gross += Math.Abs(marketValue);
            net += marketValue;
        }

        _equity.Add(new EquityPoint(
            day, valuation.Total.Amount, valuation.Cash.Amount, gross, net, _tradedValue, _fees, valuation.IsComplete));
        _tradedValue = 0m;
        _fees = 0m;
    }

    /// <summary>Adds what the instrument cost since the last time, at the rate of today.</summary>
    private void AddFeesOf(Position position)
    {
        var alreadyCounted = _feesByInstrument.GetValueOrDefault(position.Instrument);
        _fees += InBase(new Money(position.Fees - alreadyCounted, position.Currency));
        _feesByInstrument[position.Instrument] = position.Fees;
    }

    /// <summary>The amount in the base currency; zero without rate, which the valuation of the day reports.</summary>
    private decimal InBase(Money amount)
        => _portfolio.TryConvertToBase(amount, out var converted) ? converted.Amount : 0m;
}
