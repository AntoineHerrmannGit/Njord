using Njord.Analytics.Indicators;

namespace Njord.Strategies.Bricks.Measures;

/// <summary>A result of an indicator.</summary>
internal sealed class IndicatorMeasure(Indicator indicator, Func<double> read) : Measure
{
    public override double Value
        => read();

    protected internal override void Connect(BrickSite site)
        => site.Use(indicator);
}
