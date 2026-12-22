using System.Globalization;
using Njord.Composition;
using Njord.Data.Rates;
using Njord.Data.Sources;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Rates;
using Njord.Domain.Time;

namespace Njord.Connector.OfficialRates;

/// <summary>
/// The daily par yield curve of the US Treasury since 1990, from one month (three in the past) to thirty years, bills
/// included: published every working evening, one file per year.
/// </summary>
internal sealed class TreasuryCurveProvider : IRateCurveProvider
{
    private const string DayColumn = "Date";
    private const int FirstYear = 1990;
    private const double MonthsInYear = 12;

    private readonly CurveDownload _download;
    private readonly IClock _clock;

    public TreasuryCurveProvider(CurveDownload download, IClock clock)
    {
        _download = download;
        _clock = clock;
    }

    /// <inheritdoc />
    public RateCurveId Curve { get; } = new(new Currency("USD"), "PAR", new DataSource("TREASURY"));

    /// <inheritdoc />
    RateCurveId IKeyedService<RateCurveId>.Key
        => Curve;

    /// <inheritdoc />
    public async Task<RateCurveResponse> FetchAsync(DateOnly? from, CancellationToken cancellationToken)
    {
        var currentYear = DayRange.DayOf(_clock.Now).Year;
        var firstYear = from is null ? FirstYear : Math.Max(from.Value.Year, FirstYear);
        var curves = new List<PublishedRateCurve>();
        for (var year = firstYear; year <= currentYear; year++)
        {
            var response = await _download.GetAsync("The US Treasury", AddressOf(year), Read, cancellationToken).ConfigureAwait(false);
            if (response.Failure is not null && !(year == currentYear && IsNewYearWithoutFile(from, year, response.Failure)))
            {
                return response;
            }

            curves.AddRange(response.Curves);
        }

        return RateCurveResponse.Published(curves);
    }

    /// <summary>
    /// True in the first days of a year, before the Treasury publishes its first curve: there is no file yet. When the
    /// days wanted start in that year, some were recorded, so the file existed, and its absence is a failure.
    /// </summary>
    private static bool IsNewYearWithoutFile(DateOnly? from, int year, ProviderFailure failure)
        => failure.Reason == ProviderFailureReason.NotCovered && (from is null || from.Value.Year < year);

    private static Uri AddressOf(int year)
        => new(string.Create(
            CultureInfo.InvariantCulture,
            $"https://home.treasury.gov/resource-center/data-chart-center/interest-rates/daily-treasury-rates.csv/{year}/all?type=daily_treasury_yield_curve&field_tdr_date_value={year}&page&_format=csv"));

    private static List<PublishedRateCurve> Read(TextReader file)
    {
        var curves = new List<PublishedRateCurve>();
        var rows = CsvTable.Read(file, DayColumn, out var columns);
        var maturities = columns.Where(column => column != DayColumn).Select(column => (Column: column, Years: YearsOf(column))).ToList();
        foreach (var row in rows)
        {
            var yields = new List<ParYield>();
            foreach (var maturity in maturities)
            {
                var percent = row.FindNumber(maturity.Column);
                if (percent is not null)
                {
                    yields.Add(new ParYield(maturity.Years, percent.Value));
                }
            }

            if (yields.Count > 0)
            {
                curves.Add(new PublishedRateCurve(row.Day(DayColumn, "MM/dd/yyyy"), new ParYieldCurve(yields)));
            }
        }

        return curves;
    }

    /// <summary>The years of a column such as <c>1.5 Month</c>, <c>3 Mo</c> or <c>10 Yr</c>.</summary>
    private static double YearsOf(string column)
    {
        var parts = column.Split(' ');
        if (parts.Length == 2 && double.TryParse(parts[0], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var count))
        {
            switch (parts[1])
            {
                case "Mo":
                case "Month":
                    return count / MonthsInYear;
                case "Yr":
                    return count;
            }
        }

        throw new InvalidDataException($"'{column}' is not a maturity.");
    }
}
