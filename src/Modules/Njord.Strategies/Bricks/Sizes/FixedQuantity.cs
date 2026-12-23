using Njord.Domain.Numerics;

namespace Njord.Strategies.Bricks.Sizes;

/// <summary>Always the same quantity.</summary>
public sealed class FixedQuantity : Size
{
    private readonly double _quantity;

    /// <summary>Creates the size.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="quantity"/> is not positive.</exception>
    public FixedQuantity(Quantity quantity)
    {
        if (!quantity.IsPositive)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity), quantity, "The quantity must be positive.");
        }

        _quantity = quantity.ToDouble();
    }

    /// <inheritdoc />
    public override double? QuantityAt(Price price)
        => _quantity;
}
