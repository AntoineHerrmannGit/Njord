namespace Njord.Domain.Rates;

/// <summary>
/// A zero-coupon curve given by its Svensson parameters, continuously compounded: the curves of the Federal Reserve
/// staff (Gürkaynak, Sack and Wright) and of the ECB. Every maturity is computed exactly, without interpolation.
/// </summary>
public sealed class SvenssonCurve : RateCurve
{
    private const double PercentToFraction = 0.01;

    /// <summary>Creates a curve.</summary>
    /// <param name="parameters">The parameters.</param>
    /// <param name="minimumYears">The shortest maturity published.</param>
    /// <param name="maximumYears">The longest maturity published.</param>
    public SvenssonCurve(SvenssonParameters parameters, double minimumYears, double maximumYears)
        : base(minimumYears, maximumYears)
    {
        Parameters = Guard.NotNull(parameters);
    }

    /// <summary>The parameters.</summary>
    public SvenssonParameters Parameters { get; }

    /// <inheritdoc />
    public override bool HasSameFiguresAs(RateCurve other)
        => other is SvenssonCurve curve
            && curve.Parameters == Parameters
            && curve.MinimumYears.Equals(MinimumYears)
            && curve.MaximumYears.Equals(MaximumYears);

    /// <inheritdoc />
    protected override double ComputeZeroRate(double years)
    {
        if (years == 0)
        {
            return (Parameters.Beta0 + Parameters.Beta1) * PercentToFraction;
        }

        var firstDecay = Math.Exp(-years / Parameters.Tau1);
        var secondDecay = Math.Exp(-years / Parameters.Tau2);
        var firstSlope = (1 - firstDecay) / (years / Parameters.Tau1);
        var secondSlope = (1 - secondDecay) / (years / Parameters.Tau2);
        var percent = Parameters.Beta0
            + (Parameters.Beta1 * firstSlope)
            + (Parameters.Beta2 * (firstSlope - firstDecay))
            + (Parameters.Beta3 * (secondSlope - secondDecay));
        return percent * PercentToFraction;
    }
}
