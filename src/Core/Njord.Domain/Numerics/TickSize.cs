namespace Njord.Domain.Numerics;

/// <summary>
/// The price increment of an instrument: a valid price is a whole number of increments. Validation and rounding use
/// integer arithmetic only (one remainder), with no allocation and no exception, so they are safe on the hot path.
/// Prices passed in must be defined (<see cref="Price.IsDefined"/>).
/// </summary>
public readonly record struct TickSize
{
    /// <summary>Creates a tick size.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="increment"/> is not strictly positive.</exception>
    public TickSize(Price increment)
    {
        if (increment.Raw <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(increment), increment, "A tick size must be strictly positive.");
        }

        Increment = increment;
    }

    /// <summary>Smallest price step, strictly positive.</summary>
    public Price Increment { get; }

    /// <summary>True when <paramref name="price"/> is a whole number of increments.</summary>
    public bool IsOnTick(Price price)
        => price.Raw % Increment.Raw == 0;

    /// <summary>The highest valid price not above <paramref name="price"/>.</summary>
    public Price RoundDown(Price price)
        => new(price.Raw - PositiveRemainder(price));

    /// <summary>The lowest valid price not below <paramref name="price"/>.</summary>
    public Price RoundUp(Price price)
    {
        var remainder = PositiveRemainder(price);
        return remainder == 0 ? price : new Price(price.Raw - remainder + Increment.Raw);
    }

    /// <summary>The nearest valid price; a price halfway between two ticks rounds up.</summary>
    public Price RoundNearest(Price price)
    {
        var remainder = PositiveRemainder(price);
        return remainder < Increment.Raw - remainder
            ? new Price(price.Raw - remainder)
            : new Price(price.Raw - remainder + Increment.Raw);
    }

    /// <summary>Distance from <paramref name="price"/> down to the tick below, in [0, increment).</summary>
    private long PositiveRemainder(Price price)
    {
        var remainder = price.Raw % Increment.Raw;
        return remainder < 0 ? remainder + Increment.Raw : remainder;
    }
}
