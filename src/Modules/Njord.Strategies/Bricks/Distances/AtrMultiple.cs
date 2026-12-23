using Njord.Analytics.Indicators;

namespace Njord.Strategies.Bricks.Distances;

/// <summary>A number of times what the price usually moves in a bar: further when the market is nervous.</summary>
public sealed class AtrMultiple : Distance
{
    private readonly double _multiple;
    private readonly Atr _range;

    /// <summary>Creates the distance; the range is measured over 14 bars unless <paramref name="range"/> is given.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="multiple"/> is not positive.</exception>
    public AtrMultiple(double multiple, Atr? range = null)
    {
        _multiple = CheckPositive(multiple, nameof(multiple));
        _range = range ?? new Atr();
    }

    /// <inheritdoc />
    public override double At(double price)
        => _multiple * _range.Value;

    /// <inheritdoc />
    protected internal override void Connect(BrickSite site)
        => site.Use(_range);
}
