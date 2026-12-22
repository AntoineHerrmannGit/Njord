namespace Njord.Storage.Rates;

/// <summary>Svensson parameters as written in JSON, in percent and years, and the maturities published, in years.</summary>
internal sealed class SvenssonRecord
{
    public double Beta0 { get; set; }

    public double Beta1 { get; set; }

    public double Beta2 { get; set; }

    public double Beta3 { get; set; }

    public double Tau1 { get; set; }

    public double Tau2 { get; set; }

    public double MinimumYears { get; set; }

    public double MaximumYears { get; set; }
}
