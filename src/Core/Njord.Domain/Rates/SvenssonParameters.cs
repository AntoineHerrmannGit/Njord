namespace Njord.Domain.Rates;

/// <summary>
/// The six parameters of a curve of Svensson (1994), as central banks publish them: a long-term level, a slope and two
/// humps. The betas are in percent, exactly as published, so that a revision is told by comparing them.
/// </summary>
public sealed record SvenssonParameters
{
    /// <summary>Creates the parameters.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A parameter is not finite, or a tau is not strictly positive.</exception>
    public SvenssonParameters(double beta0, double beta1, double beta2, double beta3, double tau1, double tau2)
    {
        Beta0 = Finite(beta0, nameof(beta0));
        Beta1 = Finite(beta1, nameof(beta1));
        Beta2 = Finite(beta2, nameof(beta2));
        Beta3 = Finite(beta3, nameof(beta3));
        Tau1 = PositiveYears(tau1, nameof(tau1));
        Tau2 = PositiveYears(tau2, nameof(tau2));
    }

    /// <summary>The level of the longest rates, in percent.</summary>
    public double Beta0 { get; }

    /// <summary>The slope, in percent: the shortest rate is <see cref="Beta0"/> plus <see cref="Beta1"/>.</summary>
    public double Beta1 { get; }

    /// <summary>The size of the first hump, in percent.</summary>
    public double Beta2 { get; }

    /// <summary>The size of the second hump, in percent; zero for a curve of Nelson and Siegel.</summary>
    public double Beta3 { get; }

    /// <summary>The place of the first hump, in years.</summary>
    public double Tau1 { get; }

    /// <summary>The place of the second hump, in years.</summary>
    public double Tau2 { get; }

    /// <summary>The parameters of a curve of Nelson and Siegel (1987), with one hump only, as the Fed used before 1980.</summary>
    public static SvenssonParameters NelsonSiegel(double beta0, double beta1, double beta2, double tau)
        => new(beta0, beta1, beta2, 0, tau, tau);

    private static double Finite(double value, string name)
        => double.IsFinite(value) ? value : throw new ArgumentOutOfRangeException(name, value, "The parameter must be a finite number.");

    private static double PositiveYears(double value, string name)
        => double.IsFinite(value) && value > 0 ? value : throw new ArgumentOutOfRangeException(name, value, "The parameter must be strictly positive.");
}
