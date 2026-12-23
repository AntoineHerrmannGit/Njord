namespace Njord.Analytics.Indicators;

/// <summary>
/// Asymmetry of the last values around their average: positive when the largest gaps are above it, negative when they
/// are below, zero when they are balanced. Usually read on returns, such as those of a <see cref="RateOfChange"/>, where
/// a negative value warns of rare but large losses. It is the plain ratio, without correction for a small sample.
/// </summary>
public sealed class Skewness : SeriesIndicator
{
    private readonly RollingMoments _moments;

    /// <summary>Creates the indicator over the last <paramref name="length"/> values.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="length"/> is below 3.</exception>
    public Skewness(int length)
        => _moments = new RollingMoments(CheckLength(length, 3));

    /// <inheritdoc />
    protected override void Add(double value)
    {
        _moments.Add(value);
        if (_moments.IsFull)
        {
            Publish(_moments.Skewness);
        }
    }

    /// <inheritdoc />
    protected override void RescaleSeries(double factor)
        => _moments.Rescale(factor);
}
