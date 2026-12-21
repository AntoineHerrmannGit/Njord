using System.Reflection;
using Njord.Connector.Massive.Datasets;
using Njord.Data.Sources;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Connector.Massive;

/// <summary>
/// Historical market data of Massive, formerly Polygon.io (DATA-02), through its REST API: trades, quotes and bars of
/// US stocks, through the <see cref="MassiveConnection"/> of the plugin. Days are asked by runs: one request per run of
/// days with the same ticker, page after page.
/// </summary>
public sealed class MassiveHistoricalDataProvider : IHistoricalDataProvider
{
    private static readonly string _connectorVersion = typeof(MassiveHistoricalDataProvider).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown";

    private readonly MassiveConnection _connection;
    private readonly IProviderCodes _codes;

    /// <summary>Creates the connector over the access to Massive shared by the plugin.</summary>
    public MassiveHistoricalDataProvider(MassiveConnection connection, IProviderCodes codes)
    {
        _connection = connection;
        _codes = codes;
    }

    /// <inheritdoc />
    public DataSource Source
        => _connection.Options.Source;

    /// <inheritdoc />
    public TimeSpanNs SettlingDelay
        => _connection.Options.SettlingDelay;

    #region Fetching days

    /// <inheritdoc />
    public async Task<ProviderResponse<TEvent>> FetchAsync<TEvent>(
        SeriesKey series,
        DayRange days,
        CancellationToken cancellationToken)
        where TEvent : struct, IMarketDataEvent
    {
        if (series.Source != Source)
        {
            throw new ArgumentException($"{series} is not a series of {Source}.", nameof(series));
        }

        var dataset = MassiveDatasets.For<TEvent>();
        var uncovered = dataset.FindUncovered(series);
        if (uncovered is not null)
        {
            return new ProviderResponse<TEvent>(new ProviderFailure(ProviderFailureReason.NotCovered, uncovered));
        }

        var apiKey = await _connection.FindApiKeyAsync(cancellationToken);
        if (apiKey is null)
        {
            return new ProviderResponse<TEvent>(new ProviderFailure(ProviderFailureReason.Unauthorized, _connection.MissingKeyMessage));
        }

        var retrievedAt = _connection.Clock.Now;
        var fetchedDays = new List<FetchedDay<TEvent>>();
        foreach (var run in await RunsOfSameCodeAsync(series.Instrument, days, cancellationToken))
        {
            if (run.Code is null)
            {
                var message = $"No Massive ticker for {series.Instrument} from {run.Days.First} to {run.Days.Last}.";
                return new ProviderResponse<TEvent>(new ProviderFailure(ProviderFailureReason.NotCovered, message));
            }

            var firstPage = dataset.FirstPage(run.Code, series, DayRange.StartOf(run.Days.First), DayRange.StartOf(run.Days.Last.AddDays(1)));
            var fetched = await FetchAllPagesAsync(dataset, series, _connection.Address(firstPage), apiKey, cancellationToken);
            if (fetched.Failure is not null)
            {
                return new ProviderResponse<TEvent>(fetched.Failure);
            }

            try
            {
                fetchedDays.AddRange(FetchedDays.Split(run.Days, fetched.Events));
            }
            catch (InvalidDataException exception)
            {
                return new ProviderResponse<TEvent>(MassiveFailures.Unreadable(exception));
            }
        }

        var provenance = new DataProvenance(Source, $"massive:{dataset.Name}", retrievedAt, _connectorVersion);
        return new ProviderResponse<TEvent>(provenance, fetchedDays);
    }

    private async Task<List<CodeRun>> RunsOfSameCodeAsync(InstrumentId instrument, DayRange days, CancellationToken cancellationToken)
    {
        var runs = new List<CodeRun>();
        foreach (var day in days.Days)
        {
            var code = await _codes.FindCodeAsync(instrument, Source, day, cancellationToken);
            if (runs.Count > 0 && runs[^1].Code == code)
            {
                runs[^1] = runs[^1] with { Days = new DayRange(runs[^1].Days.First, day) };
            }
            else
            {
                runs.Add(new CodeRun(code, new DayRange(day, day)));
            }
        }

        return runs;
    }

    #endregion

    #region Calling the API

    private async Task<FetchedEvents<TEvent>> FetchAllPagesAsync<TEvent>(
        IMassiveDataset<TEvent> dataset,
        SeriesKey series,
        Uri firstPage,
        string apiKey,
        CancellationToken cancellationToken)
        where TEvent : struct, IMarketDataEvent
    {
        var events = new List<TEvent>();
        Uri? page = firstPage;
        while (page is not null)
        {
            var answer = await _connection.GetAsync(page, apiKey, document => dataset.ReadPage(document, series), cancellationToken);
            if (answer.Failure is not null)
            {
                return new FetchedEvents<TEvent>(answer.Failure);
            }

            events.AddRange(answer.Value!.Events);
            page = answer.Value.NextPage;
        }

        return new FetchedEvents<TEvent>(events);
    }

    #endregion
}
