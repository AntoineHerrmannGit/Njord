namespace Njord.Strategies.Bricks.Distances;

/// <summary>A part of the price: 0.05 for 5 %.</summary>
public sealed class PriceFraction : Distance
{
    private readonly double _fraction;

    /// <summary>Creates the distance.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="fraction"/> is not positive.</exception>
    public PriceFraction(double fraction)
        => _fraction = CheckPositive(fraction, nameof(fraction));

    /// <inheritdoc />
    public override double At(double price)
        => price * _fraction;
}
