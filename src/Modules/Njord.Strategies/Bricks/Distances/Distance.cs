namespace Njord.Strategies.Bricks.Distances;

/// <summary>How far from a price a stop or a target is.</summary>
public abstract class Distance : Brick
{
    /// <summary>The distance from <paramref name="price"/>, positive, in units of price.</summary>
    public abstract double At(double price);

    /// <summary>Refuses a setting that is not a positive number.</summary>
    private protected static double CheckPositive(double value, string name)
    {
        if (!double.IsFinite(value) || value <= 0d)
        {
            throw new ArgumentOutOfRangeException(name, value, "A distance must be a positive number.");
        }

        return value;
    }
}
