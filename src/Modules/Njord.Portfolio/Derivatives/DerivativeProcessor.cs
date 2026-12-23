using Njord.Domain.CorporateActions;
using Njord.Domain.Instruments;
using Njord.Domain.Instruments.Terms;
using Njord.Domain.Numerics;
using Njord.Domain.Trading;
using Njord.Execution.Orders;

namespace Njord.Portfolio.Derivatives;

/// <summary>
/// Ends the positions on futures and options (BT-05): expiry, exercise and assignment. An option that delivers its
/// underlying is closed at its intrinsic value, and the underlying is bought or sold at its market price: the cash that
/// moves is the strike, and the profit of the option stays with the option. For one thread.
/// </summary>
public sealed class DerivativeProcessor
{
    private readonly TradingPortfolio _portfolio;
    private readonly OrderManager _orders;
    private readonly IDerivativeListener _listener;
    private readonly DerivativeSettings _settings;
    private readonly Dictionary<InstrumentId, Instrument> _derivatives;

    /// <summary>Creates a processor.</summary>
    /// <param name="portfolio">The positions.</param>
    /// <param name="orders">The orders: those on a contract that ends are cancelled.</param>
    /// <param name="instruments">The instruments of the session; only futures and options are kept.</param>
    /// <param name="listener">Told of each position that ends.</param>
    /// <param name="settings">How they end.</param>
    /// <exception cref="ArgumentException">
    /// An option delivers an underlying that the session does not trade, or that is in another currency.
    /// </exception>
    public DerivativeProcessor(
        TradingPortfolio portfolio,
        OrderManager orders,
        IReadOnlyList<Instrument> instruments,
        IDerivativeListener listener,
        DerivativeSettings settings)
    {
        ArgumentNullException.ThrowIfNull(portfolio);
        ArgumentNullException.ThrowIfNull(instruments);
        _portfolio = portfolio;
        _orders = orders;
        _listener = listener;
        _settings = settings;
        _derivatives = instruments
            .Where(instrument => instrument.Terms is FutureTerms or OptionTerms)
            .ToDictionary(instrument => instrument.Id);
        foreach (var instrument in _derivatives.Values)
        {
            if (instrument.Terms is OptionTerms { Settlement: SettlementMethod.Physical } option)
            {
                CheckCanDeliver(instrument, option);
            }
        }
    }

    #region Expiry

    /// <summary>
    /// Ends <paramref name="contract"/> at the last prices known: its open orders are cancelled, and its position is
    /// settled. An option in the money is exercised or assigned.
    /// </summary>
    /// <exception cref="ArgumentException">The instrument is not a future or an option of the session.</exception>
    /// <exception cref="InvalidOperationException">An option is held, and its underlying never had a price.</exception>
    public void Expire(InstrumentId contract)
    {
        if (!_derivatives.TryGetValue(contract, out var instrument))
        {
            throw new ArgumentException($"{contract} is not a future or an option of the session.", nameof(contract));
        }

        _orders.CancelAll(contract);
        var held = _portfolio.PositionOn(contract).Quantity;
        if (held == Quantity.Zero)
        {
            return;
        }

        if (instrument.Terms is OptionTerms option)
        {
            ExpireOption(instrument, option, held);
        }
        else
        {
            ExpireFuture(instrument, (FutureTerms)instrument.Terms, held);
        }
    }

    private void ExpireFuture(Instrument instrument, FutureTerms future, Quantity held)
    {
        var kind = future.Settlement == SettlementMethod.Cash
            ? DerivativeEventKind.SettledInCash
            : DerivativeEventKind.ClosedBeforeDelivery;
        Close(instrument, held, _portfolio.LastPriceOf(instrument.Id).ToDecimal(), FeesFor(held), kind);
    }

    private void ExpireOption(Instrument instrument, OptionTerms option, Quantity held)
    {
        var underlyingPrice = UnderlyingPriceOf(instrument, option);
        var intrinsicValue = IntrinsicValueOf(option, underlyingPrice);
        if (intrinsicValue <= 0m || intrinsicValue < _settings.ExerciseThreshold)
        {
            Close(instrument, held, 0m, fees: 0m, DerivativeEventKind.ExpiredWorthless);
        }
        else if (option.Settlement == SettlementMethod.Cash)
        {
            Close(instrument, held, intrinsicValue, FeesFor(held), DerivativeEventKind.SettledInCash);
        }
        else
        {
            Deliver(instrument, option, held, underlyingPrice);
        }
    }

    #endregion

    #region Exercise and assignment

    /// <summary>
    /// Exercises at once <paramref name="quantity"/> American options held, before their expiry. The time value left is
    /// lost.
    /// </summary>
    /// <returns><see cref="ExerciseRejection.None"/> when done; otherwise why nothing changed.</returns>
    public ExerciseRejection Exercise(InstrumentId contract, Quantity quantity)
    {
        if (!_derivatives.TryGetValue(contract, out var instrument) || instrument.Terms is not OptionTerms option)
        {
            return ExerciseRejection.NotAnOption;
        }

        if (option.Style != ExerciseStyle.American)
        {
            return ExerciseRejection.OnlyAtExpiry;
        }

        if (!quantity.IsPositive || quantity > _portfolio.PositionOn(contract).Quantity)
        {
            return ExerciseRejection.NotHeld;
        }

        var underlyingPrice = _portfolio.LastPriceOf(option.Underlying);
        if (!underlyingPrice.IsDefined)
        {
            return ExerciseRejection.NoUnderlyingPrice;
        }

        var intrinsicValue = IntrinsicValueOf(option, underlyingPrice.ToDecimal());
        if (intrinsicValue <= 0m)
        {
            return ExerciseRejection.OutOfTheMoney;
        }

        if (option.Settlement == SettlementMethod.Cash)
        {
            Close(instrument, quantity, intrinsicValue, FeesFor(quantity), DerivativeEventKind.SettledInCash);
        }
        else
        {
            Deliver(instrument, option, quantity, underlyingPrice.ToDecimal());
        }

        return ExerciseRejection.None;
    }

    /// <summary>
    /// Assigns the calls sold on a share that is about to detach <paramref name="dividend"/>, when it is worth more than
    /// their time value. To be called before the portfolio receives the dividend: a share given is owed without it.
    /// </summary>
    public void AssignBefore(CashDividend dividend)
    {
        ArgumentNullException.ThrowIfNull(dividend);
        if (!_settings.AssignsBeforeDividends)
        {
            return;
        }

        foreach (var (instrument, option) in OptionsOn(dividend.Instrument))
        {
            var position = _portfolio.PositionOn(instrument.Id);
            var canBeAssigned = position.Quantity < Quantity.Zero
                && option.Right == OptionRight.Call
                && option.Style == ExerciseStyle.American
                && option.Settlement == SettlementMethod.Physical
                && dividend.AmountPerShare.Currency == instrument.Currency;
            if (!canBeAssigned)
            {
                continue;
            }

            var underlyingPrice = UnderlyingPriceOf(instrument, option);
            var intrinsicValue = IntrinsicValueOf(option, underlyingPrice);
            var timeValue = position.LastPrice.ToDecimal() - intrinsicValue;
            if (intrinsicValue > 0m && dividend.AmountPerShare.Amount > timeValue)
            {
                Deliver(instrument, option, position.Quantity, underlyingPrice);
            }
        }
    }

    #endregion

    #region Change of capital of the underlying

    /// <summary>
    /// Closes at their last price the options on <paramref name="underlying"/>, whose capital changes, and cancels their
    /// orders. The market replaces such an option by another contract, with another strike and another symbol: kept as
    /// it is, a call at 400 would be worth nothing after a 4:1 split.
    /// </summary>
    public void CloseOptionsOn(InstrumentId underlying)
    {
        foreach (var (instrument, _) in OptionsOn(underlying))
        {
            _orders.CancelAll(instrument.Id);
            var position = _portfolio.PositionOn(instrument.Id);
            if (position.IsOpen)
            {
                Close(instrument, position.Quantity, position.LastPrice.ToDecimal(), fees: 0m, DerivativeEventKind.ClosedByAdjustment);
            }
        }
    }

    #endregion

    private static decimal IntrinsicValueOf(OptionTerms option, decimal underlyingPrice)
    {
        var strike = option.Strike.ToDecimal();
        var gain = option.Right == OptionRight.Call ? underlyingPrice - strike : strike - underlyingPrice;
        return Math.Max(gain, 0m);
    }

    private List<(Instrument Instrument, OptionTerms Option)> OptionsOn(InstrumentId underlying)
    {
        var options = new List<(Instrument, OptionTerms)>();
        foreach (var instrument in _derivatives.Values)
        {
            if (instrument.Terms is OptionTerms option && option.Underlying == underlying)
            {
                options.Add((instrument, option));
            }
        }

        return options;
    }

    private decimal UnderlyingPriceOf(Instrument instrument, OptionTerms option)
    {
        var price = _portfolio.LastPriceOf(option.Underlying);
        return price.IsDefined
            ? price.ToDecimal()
            : throw new InvalidOperationException($"{instrument.Name} cannot be settled: its underlying {option.Underlying} never had a price.");
    }

    private decimal FeesFor(Quantity contracts)
        => _settings.FeePerContract * Quantity.Abs(contracts).ToDecimal();

    private void Close(Instrument instrument, Quantity held, decimal value, decimal fees, DerivativeEventKind kind)
    {
        _portfolio.TradeWithoutOrder(instrument.Id, -held, value, fees);
        _listener.OnDerivativeEvent(new DerivativeEvent(instrument.Id, kind, held, value, InstrumentId.None, Quantity.Zero));
    }

    private void Deliver(Instrument instrument, OptionTerms option, Quantity held, decimal underlyingPrice)
    {
        // A call held receives the underlying, a put held gives it; the other way round for those sold.
        var contractSize = _portfolio.PositionOn(instrument.Id).PointValue / _portfolio.PositionOn(option.Underlying).PointValue;
        var direction = option.Right == OptionRight.Call ? 1m : -1m;
        var delivered = Quantity.FromDecimal(Math.Round(held.ToDecimal() * contractSize * direction, Quantity.DecimalPlaces));
        var value = IntrinsicValueOf(option, underlyingPrice);
        _portfolio.TradeWithoutOrder(instrument.Id, -held, value, FeesFor(held));
        _portfolio.TradeWithoutOrder(option.Underlying, delivered, underlyingPrice, fees: 0m);
        var kind = held.IsPositive ? DerivativeEventKind.Exercised : DerivativeEventKind.Assigned;
        _listener.OnDerivativeEvent(new DerivativeEvent(instrument.Id, kind, held, value, option.Underlying, delivered));
    }

    private void CheckCanDeliver(Instrument instrument, OptionTerms option)
    {
        if (!_portfolio.CanHold(option.Underlying))
        {
            throw new ArgumentException($"{instrument.Name} delivers {option.Underlying}, which the session does not trade: add it.", nameof(instrument));
        }

        if (_portfolio.PositionOn(option.Underlying).Currency != _portfolio.PositionOn(instrument.Id).Currency)
        {
            throw new ArgumentException($"{instrument.Name} delivers an underlying in another currency.", nameof(instrument));
        }
    }
}
