namespace Njord.Storage.Rates;

/// <summary>A par yield as written in JSON.</summary>
internal sealed class ParYieldRecord
{
    /// <summary>The maturity, in years.</summary>
    public double Years { get; set; }

    /// <summary>The yield, in percent.</summary>
    public double Percent { get; set; }
}
