using System.Globalization;
using Njord.Composition;
using Njord.Data.Rates;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Rates;

namespace Njord.Connector.OfficialRates;

/// <summary>
/// The zero-coupon curve of the US government since 1961, estimated by the staff of the Federal Reserve on notes and
/// bonds (Gürkaynak, Sack and Wright): its Svensson parameters, with one hump only before 1980. One file holds the whole
/// history and is replaced about once a week, revisions included.
/// </summary>
internal sealed class FedCurveProvider : IRateCurveProvider
{
    private const string DayColumn = "Date";
    private const int LongestYears = 30;

    /// <summary>The second tau of a curve that has none.</summary>
    private const double NoSecondHump = -999.99;

    private static readonly Uri _address = new("https://www.federalreserve.gov/data/yield-curve-tables/feds200628.csv");

    private readonly CurveDownload _download;

    public FedCurveProvider(CurveDownload download)
    {
        _download = download;
    }

    /// <inheritdoc />
    public RateCurveId Curve { get; } = new(new Currency("USD"), "GOV", new DataSource("FED"));

    /// <inheritdoc />
    RateCurveId IKeyedService<RateCurveId>.Key
        => Curve;

    /// <inheritdoc />
    public Task<RateCurveResponse> FetchAsync(DateOnly? from, CancellationToken cancellationToken)
        => _download.GetAsync("The Federal Reserve", _address, Read, cancellationToken);

    private static List<PublishedRateCurve> Read(TextReader file)
    {
        var curves = new List<PublishedRateCurve>();
        foreach (var row in CsvTable.Read(file, DayColumn, out _))
        {
            var longestYears = FindLongestYears(row);
            if (longestYears is not null)
            {
                curves.Add(new PublishedRateCurve(row.Day(DayColumn, "yyyy-MM-dd"), new SvenssonCurve(ReadParameters(row), 1, longestYears.Value)));
            }
        }

        return curves;
    }

    /// <summary>The longest maturity with a published rate; null on a day without any, such as a holiday.</summary>
    private static int? FindLongestYears(CsvRow row)
    {
        for (var years = LongestYears; years >= 1; years--)
        {
            if (row.FindNumber(string.Create(CultureInfo.InvariantCulture, $"SVENY{years:00}")) is not null)
            {
                return years;
            }
        }

        return null;
    }

    private static SvenssonParameters ReadParameters(CsvRow row)
    {
        var beta0 = Parameter(row, "BETA0");
        var beta1 = Parameter(row, "BETA1");
        var beta2 = Parameter(row, "BETA2");
        var beta3 = Parameter(row, "BETA3");
        var tau1 = Parameter(row, "TAU1");
        var tau2 = Parameter(row, "TAU2");
        if (beta3 == 0 && tau2 == NoSecondHump)
        {
            return SvenssonParameters.NelsonSiegel(beta0, beta1, beta2, tau1);
        }

        return new SvenssonParameters(beta0, beta1, beta2, beta3, tau1, tau2);
    }

    private static double Parameter(CsvRow row, string column)
        => row.FindNumber(column) ?? throw new InvalidDataException($"{row.Text(DayColumn)} has rates but no {column}.");
}
