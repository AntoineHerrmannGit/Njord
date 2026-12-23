namespace Njord.Strategies.Bricks.Distances;

/// <summary>A number of times the distance of the stop at the entry: a target at 2 earns twice what was risked.</summary>
public sealed class RiskMultiple : Distance
{
    private readonly double _multiple;

    /// <summary>Creates the distance.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="multiple"/> is not positive.</exception>
    public RiskMultiple(double multiple)
        => _multiple = CheckPositive(multiple, nameof(multiple));

    /// <inheritdoc />
    public override double At(double price)
        => _multiple * Site.Position.InitialRisk;

    /// <inheritdoc />
    protected internal override void Connect(BrickSite site)
        => site.NeedStop();
}
