using Njord.Domain.Currencies;
using Njord.Domain.Instruments;
using Njord.Domain.Numerics;

namespace Njord.Strategies;

/// <summary>An instrument of the session of a strategy.</summary>
/// <param name="Symbol">The symbol it was asked by, e.g. <c>EQ:AAPL.US</c>.</param>
/// <param name="Definition">All that is known of it: name, currency, expiry, trading rules…</param>
public sealed record StrategyInstrument(NjordSymbol Symbol, Instrument Definition)
{
    /// <summary>Its identity, which events and orders carry.</summary>
    public InstrumentId Id
        => Definition.Id;

    /// <summary>
    /// The highest price of the tick grid that is not above <paramref name="price"/>: an order at another price would be
    /// rejected.
    /// </summary>
    /// <exception cref="InvalidOperationException">The instrument cannot be traded, or has no tick at this price.</exception>
    public Price RoundDown(Price price)
        => TickAt(price).RoundDown(price);

    /// <summary>The lowest price of the tick grid that is not below <paramref name="price"/>.</summary>
    /// <exception cref="InvalidOperationException">The instrument cannot be traded, or has no tick at this price.</exception>
    public Price RoundUp(Price price)
        => TickAt(price).RoundUp(price);

    /// <summary>The largest whole number of lots that is not more than <paramref name="quantity"/>; zero below one lot.</summary>
    /// <exception cref="InvalidOperationException">The instrument cannot be traded.</exception>
    public Quantity RoundToLots(Quantity quantity)
    {
        var lot = Rules.LotSize;
        return lot * (quantity.Raw / lot.Raw);
    }

    /// <summary>What <paramref name="quantity"/> is worth at <paramref name="price"/>, in the currency of the instrument.</summary>
    /// <exception cref="InvalidOperationException">The instrument cannot be traded.</exception>
    public Money ValueOf(Price price, Quantity quantity)
        => new(price.ToDecimal() * quantity.ToDecimal() * Rules.Multiplier, Definition.Currency);

    private TradingRules Rules
        => Definition.Trading ?? throw new InvalidOperationException($"{Symbol} cannot be traded: it has no trading rules.");

    private TickSize TickAt(Price price)
        => Rules.TickTable.TryGetTick(price, out var tick) ? tick : throw new InvalidOperationException($"{Symbol} has no tick at {price}.");
}
