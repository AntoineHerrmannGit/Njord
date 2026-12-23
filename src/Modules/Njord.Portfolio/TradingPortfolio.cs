using Njord.Domain.Calendars;
using Njord.Domain.CorporateActions;
using Njord.Domain.Currencies;
using Njord.Domain.Instruments;
using Njord.Domain.Numerics;
using Njord.Domain.Trading;
using Njord.Execution.Orders;

namespace Njord.Portfolio;

/// <summary>
/// The positions and the cash of a session (BT-06): it listens to the fills, applies the corporate actions, and values
/// everything in its base currency. Trades are settled at once. The cash may become negative: nothing checks here that
/// a purchase can be paid. For one thread, off the hot path of the live trading.
/// </summary>
public sealed class TradingPortfolio : IOrderListener, IPortfolioView
{
    private static readonly Currency _pivot = new("USD");

    private readonly InstrumentSpecTable _specs;
    private readonly CurrencyTable _currencies;
    private readonly Position[] _positions;
    private readonly SortedDictionary<string, Money> _cash = new(StringComparer.Ordinal);
    private readonly List<PendingPayment> _pendingPayments = [];
    private readonly Dictionary<(Currency Base, Currency Quote), ExchangeRate> _rates = [];
    private readonly Dictionary<InstrumentId, Price> _pricesNotTraded = [];
    private ExchangeRateTable? _rateTable;

    /// <summary>Creates a portfolio that holds only cash.</summary>
    /// <param name="specs">The instruments of the session.</param>
    /// <param name="currencies">Definitions of the currencies.</param>
    /// <param name="initialCash">The cash at the start; its currency is the one the portfolio is valued in.</param>
    /// <exception cref="ArgumentException">A currency is unknown.</exception>
    public TradingPortfolio(InstrumentSpecTable specs, CurrencyTable currencies, Money initialCash)
    {
        ArgumentNullException.ThrowIfNull(specs);
        ArgumentNullException.ThrowIfNull(currencies);
        _specs = specs;
        _currencies = currencies;
        BaseCurrency = currencies.ToSettlement(initialCash).Currency;
        _positions = new Position[specs.Count];
        for (var slot = 0; slot < specs.Count; slot++)
        {
            _positions[slot] = EmptyPositionOf(in specs[slot]);
        }

        Credit(initialCash);
    }

    #region Reading the portfolio

    /// <summary>Currency the portfolio is valued in.</summary>
    public Currency BaseCurrency { get; }

    /// <summary>The cash, one amount per settlement currency.</summary>
    public IReadOnlyCollection<Money> Cash
        => _cash.Values;

    /// <summary>Dividends earned and owed, not paid yet.</summary>
    public IReadOnlyList<PendingPayment> PendingPayments
        => _pendingPayments;

    /// <summary>The position on <paramref name="instrument"/>, empty when nothing is held.</summary>
    /// <exception cref="ArgumentException">The instrument is not one of the session.</exception>
    public Position PositionOn(InstrumentId instrument)
        => _positions[SlotOf(instrument)];

    /// <summary>True when <paramref name="instrument"/> is traded in the session, so that a position on it is possible.</summary>
    public bool CanHold(InstrumentId instrument)
        => _specs.TryGetSlot(instrument, out _);

    /// <summary>The position of every instrument that was traded or received, closed ones included.</summary>
    public IEnumerable<Position> Positions
        => _positions.Where(position => position.IsOpen || position.TotalPnl != 0m || position.Fees != 0m);

    #endregion

    #region Trading

    /// <inheritdoc />
    public void OnOrderEvent(in Order order, in OrderEvent orderEvent)
    {
        if (orderEvent.Kind != OrderEventKind.Filled)
        {
            return;
        }

        var slot = SlotOf(order.Request.Instrument);
        ref readonly var spec = ref _specs[slot];
        var traded = order.Request.Side == OrderSide.Buy ? orderEvent.Quantity : -orderEvent.Quantity;
        TradeWithoutOrder(spec.Id, traded, orderEvent.Price.ToDecimal(), orderEvent.Fees);
        Mark(spec.Id, orderEvent.Price);
    }

    /// <summary>
    /// Changes a position for another reason than an order, such as an expiry or a delivery. The last price stays.
    /// </summary>
    internal void TradeWithoutOrder(InstrumentId instrument, Quantity traded, decimal price, decimal fees)
    {
        var slot = SlotOf(instrument);
        Trade(slot, traded, price);
        var settledFees = _currencies.ToSettlement(new Money(fees, _specs[slot].Currency));
        Credit(-settledFees);
        _positions[slot] = _positions[slot].WithFees(settledFees.Amount);
    }

    /// <summary>
    /// Pays the gains and losses of the day on the futures of <paramref name="calendar"/>, at their last price: to be
    /// called when its session closes. The value of the portfolio does not change.
    /// </summary>
    public void SettleFutures(TradingCalendarId calendar)
    {
        for (var slot = 0; slot < _positions.Length; slot++)
        {
            var position = _positions[slot];
            if (_specs[slot].Calendar == calendar && position.Kind == PositionKind.SettledByDifference && position.IsOpen)
            {
                Credit(new Money(position.UnrealizedPnl - position.SettledPnl, position.Currency));
                _positions[slot] = position.WithProfitSettled();
            }
        }
    }

    private void Trade(int slot, Quantity traded, decimal price)
    {
        ref readonly var spec = ref _specs[slot];
        var before = _positions[slot];
        var after = before.AfterTrade(traded, price);
        _positions[slot] = after;
        if (after.Kind == PositionKind.SettledByDifference)
        {
            // The part of the gain already paid at the end of the previous days is not paid twice.
            var alreadyPaid = before.SettledPnl - after.SettledPnl;
            Credit(new Money(after.RealizedPnl - before.RealizedPnl - alreadyPaid, after.Currency));
            return;
        }

        Credit(new Money(-after.AmountOf(traded, price), after.Currency));
        if (after.Kind == PositionKind.CurrencyExchange)
        {
            Credit(new Money(traded.ToDecimal() * spec.Multiplier.ToDecimal(), spec.BaseCurrency));
        }
    }

    #endregion

    #region Valuation

    /// <summary>
    /// The last price of <paramref name="instrument"/> is <paramref name="price"/>; that of a currency pair is also an
    /// exchange rate. The instrument may be one that is not traded, such as the index of an option. An undefined price
    /// changes nothing.
    /// </summary>
    public void Mark(InstrumentId instrument, Price price)
    {
        if (!price.IsDefined)
        {
            return;
        }

        if (!_specs.TryGetSlot(instrument, out var slot))
        {
            _pricesNotTraded[instrument] = price;
            return;
        }

        _positions[slot] = _positions[slot].WithLastPrice(price);
        ref readonly var spec = ref _specs[slot];
        if (spec.AssetClass == AssetClass.Fx && price > Price.Zero)
        {
            SetRate(new ExchangeRate(spec.BaseCurrency, spec.QuoteCurrency, price.ToDecimal()));
        }
    }

    /// <summary>The last price of <paramref name="instrument"/>, traded or not; undefined before the first one.</summary>
    public Price LastPriceOf(InstrumentId instrument)
    {
        if (_specs.TryGetSlot(instrument, out var slot))
        {
            return _positions[slot].LastPrice;
        }

        return _pricesNotTraded.GetValueOrDefault(instrument, Price.Undefined);
    }

    /// <summary>Sets an exchange rate, e.g. of a pair that is not traded. It replaces the one of the same pair.</summary>
    public void SetRate(ExchangeRate rate)
    {
        _rates.Remove((rate.Quote, rate.Base));
        _rates[(rate.Base, rate.Quote)] = rate;
        _rateTable = null;
    }

    /// <summary>Values the portfolio at the last prices and rates.</summary>
    public PortfolioValuation Value()
    {
        var missingRates = new List<Currency>();
        var openPositions = _positions.Where(position => position.IsOpen).ToList();
        return new PortfolioValuation(
            TotalOf(_cash.Values, missingRates),
            TotalOf(_pendingPayments.Select(payment => payment.Amount), missingRates),
            TotalOf(openPositions.Select(position => new Money(position.Value, position.Currency)), missingRates),
            missingRates,
            openPositions.Where(position => !position.LastPrice.IsDefined).Select(position => position.Instrument).ToList());
    }

    /// <inheritdoc />
    public bool TryConvertToBase(Money amount, out Money converted)
    {
        _rateTable ??= new ExchangeRateTable(_currencies, _pivot, _rates.Values.ToList());
        return _rateTable.TryConvert(amount, BaseCurrency, out converted);
    }

    private Money TotalOf(IEnumerable<Money> amounts, List<Currency> missingRates)
    {
        var total = Money.Zero(BaseCurrency);
        foreach (var amount in amounts)
        {
            if (amount.IsZero)
            {
                continue;
            }

            if (TryConvertToBase(amount, out var converted))
            {
                total += converted;
            }
            else if (!missingRates.Contains(amount.Currency))
            {
                missingRates.Add(amount.Currency);
            }
        }

        return total;
    }

    #endregion

    #region Corporate actions

    /// <summary>
    /// Applies <paramref name="action"/> to the position held when its ex-date starts. Shares change hands at
    /// once, cash is earned now and paid on its payment date. A short position owes what a long one receives.
    /// </summary>
    public void Apply(CorporateAction action)
    {
        ArgumentNullException.ThrowIfNull(action);
        var slot = SlotOf(action.Instrument);
        var held = _positions[slot].Quantity;
        if (held == Quantity.Zero)
        {
            return;
        }

        foreach (var entitlement in action.EntitlementsFor(held))
        {
            switch (entitlement)
            {
                case CashEntitlement cash:
                    var amount = _currencies.ToSettlement(cash.Amount);
                    _pendingPayments.Add(new PendingPayment(amount, cash.Date));
                    AddIncome(slot, amount);
                    break;
                case ShareEntitlement shares when shares.Instrument == action.Instrument:
                    ChangeShareCount(slot, shares.Quantity);
                    break;
                case ShareEntitlement shares:
                    // The cost stays on the parent: only the split of the profit between the two depends on it.
                    var received = SlotOf(shares.Instrument);
                    _positions[received] = _positions[received].WithReceived(shares.Quantity);
                    break;
                default:
                    throw new InvalidOperationException($"{entitlement} is not an entitlement the portfolio can hold.");
            }
        }
    }

    /// <summary>Moves to the cash the payments due on <paramref name="day"/> or before.</summary>
    public void PayUntil(DateOnly day)
    {
        foreach (var payment in _pendingPayments.Where(payment => payment.Date <= day))
        {
            Credit(payment.Amount);
        }

        _pendingPayments.RemoveAll(payment => payment.Date <= day);
    }

    private void AddIncome(int slot, Money amount)
    {
        // A dividend declared in another currency than the share is counted in the cash, and not in the position.
        if (amount.Currency == _positions[slot].Currency)
        {
            _positions[slot] = _positions[slot].WithIncome(amount.Amount);
        }
    }

    /// <summary>
    /// Changes the number of shares, and the last price in proportion, so that the value stays the same until the next
    /// price. A fraction of a lot cannot be traded: it is paid in cash at this price.
    /// </summary>
    private void ChangeShareCount(int slot, Quantity added)
    {
        var before = _positions[slot];
        var after = before.WithReceived(added);
        if (!before.LastPrice.IsDefined || !after.IsOpen)
        {
            _positions[slot] = after;
            return;
        }

        var price = before.LastPrice.ToDecimal() * before.Quantity.ToDecimal() / after.Quantity.ToDecimal();
        _positions[slot] = after.WithLastPrice(Price.FromDecimal(Math.Round(price, Price.DecimalPlaces)));
        var fraction = new Quantity(after.Quantity.Raw % _specs[slot].LotSize.Raw);
        if (fraction != Quantity.Zero)
        {
            Trade(slot, -fraction, price);
        }
    }

    #endregion

    private static PositionKind KindOf(AssetClass assetClass)
        => assetClass switch
        {
            AssetClass.Equity or AssetClass.Option => PositionKind.Owned,
            AssetClass.Future => PositionKind.SettledByDifference,
            AssetClass.Fx => PositionKind.CurrencyExchange,
            _ => throw new ArgumentException($"The portfolio cannot hold an instrument of class {assetClass} yet.", nameof(assetClass)),
        };

    private Position EmptyPositionOf(in InstrumentSpec spec)
    {
        var point = _currencies.ToSettlement(new Money(spec.Multiplier.ToDecimal(), spec.Currency));
        return new Position(spec.Id, KindOf(spec.AssetClass), point.Currency, point.Amount);
    }

    private int SlotOf(InstrumentId instrument)
        => _specs.TryGetSlot(instrument, out var slot)
            ? slot
            : throw new ArgumentException($"{instrument} is not an instrument of the session.", nameof(instrument));

    private void Credit(Money amount)
    {
        var settled = _currencies.ToSettlement(amount);
        var code = settled.Currency.ToString();
        _cash[code] = _cash.TryGetValue(code, out var balance) ? balance + settled : settled;
    }
}
