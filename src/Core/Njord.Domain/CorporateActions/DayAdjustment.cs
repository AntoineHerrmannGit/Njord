using Njord.Domain.MarketData;
using Njord.Domain.Numerics;

namespace Njord.Domain.CorporateActions;

/// <summary>
/// What the market data of one trading day are multiplied by to compare with those of the reference day: 0.25 for the
/// prices and 4 for the volumes before a 4:1 split. Results are rounded half away from zero to the scale of prices
/// (10⁻⁹) and quantities (10⁻⁶).
/// </summary>
/// <param name="PriceFactor">The factor of the prices.</param>
/// <param name="VolumeFactor">The factor of the volumes and sizes; cash dividends leave it unchanged.</param>
public readonly record struct DayAdjustment(decimal PriceFactor, decimal VolumeFactor)
{
    /// <summary>No adjustment.</summary>
    public static DayAdjustment None
        => new(1m, 1m);

    /// <summary><paramref name="price"/> adjusted; an undefined price stays undefined.</summary>
    public Price ApplyTo(Price price)
    {
        if (!price.IsDefined)
        {
            return price;
        }

        return Price.FromDecimal(Math.Round(price.ToDecimal() * PriceFactor, 9, MidpointRounding.AwayFromZero));
    }

    /// <summary><paramref name="quantity"/> adjusted.</summary>
    public Quantity ApplyTo(Quantity quantity)
        => Quantity.FromDecimal(Math.Round(quantity.ToDecimal() * VolumeFactor, Quantity.DecimalPlaces, MidpointRounding.AwayFromZero));

    /// <summary><paramref name="trade"/> with its price and size adjusted.</summary>
    public Trade ApplyTo(Trade trade)
        => trade with { Price = ApplyTo(trade.Price), Size = ApplyTo(trade.Size) };

    /// <summary><paramref name="quote"/> with its prices and sizes adjusted.</summary>
    public Quote ApplyTo(Quote quote)
        => quote with
        {
            Bid = ApplyTo(quote.Bid),
            BidSize = ApplyTo(quote.BidSize),
            Ask = ApplyTo(quote.Ask),
            AskSize = ApplyTo(quote.AskSize),
        };

    /// <summary><paramref name="bar"/> with its prices and volume adjusted.</summary>
    public Bar ApplyTo(Bar bar)
        => new(
            bar.Instrument,
            bar.Period,
            bar.Start,
            ApplyTo(bar.Open),
            ApplyTo(bar.High),
            ApplyTo(bar.Low),
            ApplyTo(bar.Close),
            ApplyTo(bar.Volume));
}
