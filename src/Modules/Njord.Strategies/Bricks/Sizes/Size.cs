using Njord.Domain.Numerics;

namespace Njord.Strategies.Bricks.Sizes;

/// <summary>How much to trade at an entry.</summary>
public abstract class Size : Brick
{
    /// <summary>
    /// The quantity to enter at about <paramref name="price"/>, before it is rounded down to whole lots; null when it
    /// cannot be computed, for lack of a price or of an exchange rate.
    /// </summary>
    public abstract double? QuantityAt(Price price);

    /// <summary>The value of the portfolio, in its base currency; null when it is not known.</summary>
    protected double? FindCapital()
        => (double?)Site.Portfolio.TotalValue?.Amount;

    /// <summary>What one unit is worth at <paramref name="price"/>, in the base currency; null when no exchange rate is known.</summary>
    protected double? FindUnitValue(Price price)
    {
        var value = Site.Instrument.ValueOf(price, Quantity.FromDecimal(1m));
        return (double?)Site.Portfolio.ConvertToBase(value)?.Amount;
    }

    /// <summary>Refuses a part of the capital that is not a positive number.</summary>
    private protected static double CheckPart(double part, string name)
    {
        if (!double.IsFinite(part) || part <= 0d)
        {
            throw new ArgumentOutOfRangeException(name, part, "A part of the capital must be a positive number.");
        }

        return part;
    }
}
