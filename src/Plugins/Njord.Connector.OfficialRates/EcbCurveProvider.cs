using System.Globalization;
using Njord.Composition;
using Njord.Data.Rates;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Rates;

namespace Njord.Connector.OfficialRates;

/// <summary>
/// A zero-coupon curve of the governments of the euro area since September 2004: the Svensson parameters published by the
/// ECB every working day around noon, for the day before. Rates go from three months to thirty years.
/// </summary>
internal abstract class EcbCurveProvider : IRateCurveProvider
{
    private const string DayColumn = "TIME_PERIOD";
    private const string ParameterColumn = "DATA_TYPE_FM";
    private const string ValueColumn = "OBS_VALUE";
    private const double ShortestYears = 0.25;
    private const double LongestYears = 30;

    private readonly CurveDownload _download;
    private readonly string _issuers;

    /// <summary>Creates the provider of a curve.</summary>
    /// <param name="download">The download shared by the plugin.</param>
    /// <param name="kind">The kind of the curve in Njord.</param>
    /// <param name="issuers">The code of its issuers at the ECB.</param>
    protected EcbCurveProvider(CurveDownload download, string kind, string issuers)
    {
        _download = download;
        _issuers = issuers;
        Curve = new RateCurveId(new Currency("EUR"), kind, new DataSource("ECB"));
    }

    /// <inheritdoc />
    public RateCurveId Curve { get; }

    /// <inheritdoc />
    RateCurveId IKeyedService<RateCurveId>.Key
        => Curve;

    /// <inheritdoc />
    public Task<RateCurveResponse> FetchAsync(DateOnly? from, CancellationToken cancellationToken)
    {
        var address = $"https://data-api.ecb.europa.eu/service/data/YC/B.U2.EUR.4F.{_issuers}.SV_C_YM.BETA0+BETA1+BETA2+BETA3+TAU1+TAU2?format=csvdata&detail=dataonly";
        if (from is not null)
        {
            address += string.Create(CultureInfo.InvariantCulture, $"&startPeriod={from.Value:yyyy-MM-dd}");
        }

        return _download.GetAsync("The ECB", new Uri(address), Read, cancellationToken);
    }

    /// <summary>Gathers the parameters of each day: the file has one line per parameter and day.</summary>
    private static List<PublishedRateCurve> Read(TextReader file)
    {
        var parametersByDay = new SortedDictionary<DateOnly, Dictionary<string, double>>();
        foreach (var row in CsvTable.Read(file, "KEY", out _))
        {
            var value = row.FindNumber(ValueColumn);
            if (value is null)
            {
                continue;
            }

            var day = row.Day(DayColumn, "yyyy-MM-dd");
            if (!parametersByDay.TryGetValue(day, out var parameters))
            {
                parameters = new Dictionary<string, double>(StringComparer.Ordinal);
                parametersByDay.Add(day, parameters);
            }

            parameters[row.Text(ParameterColumn)] = value.Value;
        }

        return parametersByDay.Select(entry => new PublishedRateCurve(entry.Key, ToCurve(entry.Key, entry.Value))).ToList();
    }

    private static SvenssonCurve ToCurve(DateOnly day, Dictionary<string, double> parameters)
    {
        double Parameter(string name)
            => parameters.TryGetValue(name, out var value) ? value : throw new InvalidDataException($"{day:yyyy-MM-dd} has no {name}.");

        var svensson = new SvenssonParameters(
            Parameter("BETA0"), Parameter("BETA1"), Parameter("BETA2"), Parameter("BETA3"), Parameter("TAU1"), Parameter("TAU2"));
        return new SvenssonCurve(svensson, ShortestYears, LongestYears);
    }
}
