using Njord.Analytics.Indicators;
using Njord.Domain.MarketData;

namespace Njord.Strategies.Bricks.Measures;

/// <summary>A part of the last bar.</summary>
internal sealed class BarMeasure(BarInput input) : Measure
{
    private double _value = double.NaN;

    public override double Value
        => _value;

    protected internal override void Update(in Bar bar)
        => _value = input.ReadFrom(in bar);
}
