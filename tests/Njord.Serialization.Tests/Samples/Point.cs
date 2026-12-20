namespace Njord.Serialization.Tests.Samples;

/// <summary>A fixed-size struct decomposed through its constructor.</summary>
public readonly struct Point
{
    public Point(long x, long y)
    {
        X = x;
        Y = y;
    }

    public long X { get; }

    public long Y { get; }
}
