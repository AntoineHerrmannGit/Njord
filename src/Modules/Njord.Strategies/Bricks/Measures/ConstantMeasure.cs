namespace Njord.Strategies.Bricks.Measures;

/// <summary>A number that does not change.</summary>
internal sealed class ConstantMeasure(double value) : Measure
{
    public override double Value
        => value;
}
