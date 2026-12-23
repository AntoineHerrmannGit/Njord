using Njord.Domain.Instruments;
using Njord.Domain.Numerics;

namespace Njord.Portfolio;

/// <summary>
/// What is held of an instrument, positive when long and negative when short, at its average cost, with the profit it
/// made so far. Amounts are in <see cref="Currency"/>, the settlement currency of the instrument. It never changes:
/// each method gives the next state.
/// </summary>
public readonly record struct Position
{
    /// <summary>Creates an empty position.</summary>
    /// <param name="instrument">The instrument.</param>
    /// <param name="kind">What trading it does to the cash.</param>
    /// <param name="currency">Settlement currency: pounds for a share quoted in pence.</param>
    /// <param name="pointValue">Value in <paramref name="currency"/> of one point of price for one unit.</param>
    public Position(InstrumentId instrument, PositionKind kind, Currency currency, decimal pointValue)
    {
        Instrument = instrument;
        Kind = kind;
        Currency = currency;
        PointValue = pointValue;
        LastPrice = Price.Undefined;
    }

    /// <summary>The instrument.</summary>
    public InstrumentId Instrument { get; }

    /// <summary>What trading it does to the cash.</summary>
    public PositionKind Kind { get; }

    /// <summary>Currency of the amounts.</summary>
    public Currency Currency { get; }

    /// <summary>Value of one point of price for one unit.</summary>
    public decimal PointValue { get; }

    /// <summary>Quantity held; negative when short.</summary>
    public Quantity Quantity { get; private init; }

    /// <summary>What the quantity held cost, fees excluded; negative when short: what its sale brought.</summary>
    public decimal CostBasis { get; private init; }

    /// <summary>Profit of what was closed, fees excluded.</summary>
    public decimal RealizedPnl { get; private init; }

    /// <summary>Dividends received, or owed when short, from their ex-date.</summary>
    public decimal Income { get; private init; }

    /// <summary>Fees and taxes paid.</summary>
    public decimal Fees { get; private init; }

    /// <summary>
    /// Part of <see cref="UnrealizedPnl"/> already in the cash, because a future pays its gains and losses every day.
    /// </summary>
    public decimal SettledPnl { get; private init; }

    /// <summary>Last price known; <see cref="Price.Undefined"/> before the first one.</summary>
    public Price LastPrice { get; private init; }

    /// <summary>True when something is held.</summary>
    public bool IsOpen
        => Quantity != Quantity.Zero;

    /// <summary>Average price of the quantity held; zero when nothing is.</summary>
    public decimal AverageCost
        => IsOpen ? CostBasis / (Quantity.ToDecimal() * PointValue) : 0m;

    /// <summary>Profit of the quantity held at the last price; zero without price.</summary>
    public decimal UnrealizedPnl
        => LastPrice.IsDefined ? AmountOf(Quantity, LastPrice.ToDecimal()) - CostBasis : 0m;

    /// <summary>Everything the instrument brought, fees and taxes deducted.</summary>
    public decimal TotalPnl
        => RealizedPnl + UnrealizedPnl + Income - Fees;

    /// <summary>
    /// What the quantity held is worth on the market, negative when short, whatever was paid for it: the size of the
    /// position. Zero without price.
    /// </summary>
    public decimal MarketValue
        => LastPrice.IsDefined ? AmountOf(Quantity, LastPrice.ToDecimal()) : 0m;

    /// <summary>What the position adds to the value of the portfolio, beside the cash.</summary>
    public decimal Value
        => Kind switch
        {
            PositionKind.Owned => MarketValue,
            PositionKind.SettledByDifference => UnrealizedPnl - SettledPnl,
            _ => 0m,
        };

    /// <summary>The value of <paramref name="quantity"/> units at <paramref name="price"/>.</summary>
    public decimal AmountOf(Quantity quantity, decimal price)
        => quantity.ToDecimal() * price * PointValue;

    /// <summary>
    /// The position after buying <paramref name="traded"/> units, or selling them when negative. Reducing a position
    /// realizes the profit of the part closed at its average cost; going beyond zero opens the other side.
    /// </summary>
    public Position AfterTrade(Quantity traded, decimal price)
    {
        var isIncrease = !IsOpen || (Quantity > Quantity.Zero) == (traded > Quantity.Zero);
        if (isIncrease)
        {
            return this with { Quantity = Quantity + traded, CostBasis = CostBasis + AmountOf(traded, price) };
        }

        var isPartialClose = Quantity.Abs(traded) < Quantity.Abs(Quantity);
        var closed = isPartialClose ? traded : -Quantity;
        var costOfClosed = isPartialClose ? CostBasis * Quantity.Abs(traded).ToDecimal() / Quantity.Abs(Quantity).ToDecimal() : CostBasis;
        var settledOfClosed = isPartialClose ? SettledPnl * Quantity.Abs(traded).ToDecimal() / Quantity.Abs(Quantity).ToDecimal() : SettledPnl;
        var opened = traded - closed;
        return this with
        {
            Quantity = Quantity + traded,
            CostBasis = CostBasis - costOfClosed + AmountOf(opened, price),
            RealizedPnl = RealizedPnl - AmountOf(closed, price) - costOfClosed,
            SettledPnl = SettledPnl - settledOfClosed,
        };
    }

    /// <summary>The position once its profit at the last price was paid.</summary>
    public Position WithProfitSettled()
        => this with { SettledPnl = UnrealizedPnl };

    /// <summary>The position with <paramref name="added"/> units received for nothing, or removed when negative.</summary>
    public Position WithReceived(Quantity added)
        => this with { Quantity = Quantity + added };

    /// <summary>The position once <paramref name="fees"/> more were paid.</summary>
    public Position WithFees(decimal fees)
        => this with { Fees = Fees + fees };

    /// <summary>The position once <paramref name="income"/> more was earned, or owed when negative.</summary>
    public Position WithIncome(decimal income)
        => this with { Income = Income + income };

    /// <summary>The position valued at <paramref name="price"/>.</summary>
    public Position WithLastPrice(Price price)
        => this with { LastPrice = price };
}
