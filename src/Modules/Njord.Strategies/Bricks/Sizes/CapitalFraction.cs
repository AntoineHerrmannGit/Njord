using Njord.Domain.Numerics;

namespace Njord.Strategies.Bricks.Sizes;

/// <summary>
/// A part of the value of the portfolio: 0.5 to invest half of it. It counts for each instrument: with four of them,
/// 0.25 each invests everything.
/// </summary>
public sealed class CapitalFraction : Size
{
    private readonly double _fraction;

    /// <summary>Creates the size.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="fraction"/> is not positive.</exception>
    public CapitalFraction(double fraction)
        => _fraction = CheckPart(fraction, nameof(fraction));

    /// <inheritdoc />
    public override double? QuantityAt(Price price)
        => _fraction * FindCapital() / FindUnitValue(price);
}
