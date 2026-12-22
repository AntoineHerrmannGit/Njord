namespace Njord.Storage.Rates;

/// <summary>
/// The curve of a day as written in JSON, with the figures of its source, in percent: either its Svensson parameters,
/// or its par yields.
/// </summary>
internal sealed class RateCurveRecord
{
    /// <summary>The day of the rates, as <c>yyyy-MM-dd</c>.</summary>
    public DateOnly Day { get; set; }

    /// <summary>When Njord recorded it, in UTC.</summary>
    public DateTime KnownSince { get; set; }

    /// <summary>The Svensson parameters of the curve; left out for par yields.</summary>
    public SvenssonRecord? Svensson { get; set; }

    /// <summary>The par yields of the curve; left out for Svensson parameters.</summary>
    public List<ParYieldRecord>? ParYields { get; set; }
}
