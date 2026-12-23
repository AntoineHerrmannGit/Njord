namespace Njord.Strategies.Bricks.Conditions;

/// <summary>
/// Finds when a value passes above another. It remembers on which side it was, not the values: a split between two bars
/// changes the prices, not the side.
/// </summary>
internal sealed class CrossingDetector
{
    /// <summary>Null until both values are known.</summary>
    private bool? _wasAbove;

    /// <summary>Adds the values of a bar; true when <paramref name="value"/> is now above, and was not.</summary>
    public bool IsCrossedUp(double value, double reference)
    {
        if (double.IsNaN(value) || double.IsNaN(reference))
        {
            return false;
        }

        // Equal: still on the side it comes from.
        var isAbove = value == reference ? _wasAbove == true : value > reference;
        var isCrossed = isAbove && _wasAbove == false;
        _wasAbove = isAbove;
        return isCrossed;
    }
}
