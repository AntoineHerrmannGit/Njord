using Njord.Domain.Numerics;

namespace Njord.Strategies.Bricks.Sizes;

/// <summary>
/// The quantity that loses a given part of the value of the portfolio when the stop is reached: 0.01 to lose 1 %, a gap
/// of the market apart. The closer the stop, the larger the position, up to <see cref="LargestPosition"/>.
/// </summary>
public sealed class RiskFraction : Size
{
    private readonly double _fraction;
    private readonly double _largestPosition = 1d;

    /// <summary>Creates the size.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="fraction"/> is not positive.</exception>
    public RiskFraction(double fraction)
        => _fraction = CheckPart(fraction, nameof(fraction));

    /// <summary>
    /// The largest value of the position, as a part of the portfolio: 1 unless told otherwise, so that a very close stop
    /// does not lead to borrow.
    /// </summary>
    public double LargestPosition
    {
        get
            => _largestPosition;
        init
            => _largestPosition = CheckPart(value, nameof(value));
    }

    /// <inheritdoc />
    public override double? QuantityAt(Price price)
    {
        var largest = LargestPosition * FindCapital() / FindUnitValue(price);
        if (largest is null)
        {
            return null;
        }

        // A unit loses the part of its value that the stop is away from the price.
        var partLost = Site.StopDistanceAt(price.ToDouble()) / price.ToDouble();
        return Math.Min(largest.Value, largest.Value / LargestPosition * _fraction / partLost);
    }

    /// <inheritdoc />
    protected internal override void Connect(BrickSite site)
        => site.NeedStop();
}
