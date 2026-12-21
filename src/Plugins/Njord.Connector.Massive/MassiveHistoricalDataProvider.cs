using System.Net.Http.Headers;
using System.Reflection;
using System.Text.Json;
using Njord.Connector.Massive.Datasets;
using Njord.Data.Sources;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Time;
using Njord.Plugins.Abstractions;
using Njord.Security.Secrets;

namespace Njord.Connector.Massive;

/// <summary>
/// Historical market data of Massive, formerly Polygon.io (DATA-02), through its REST API: trades, quotes and bars of
/// US stocks. The API key comes from the secret provider and goes in a header, never in an address; calls are paced
/// to the limit of the plan. Days are asked by runs: one request per run of days with the same ticker, page after page.
/// </summary>
public sealed class MassiveHistoricalDataProvider : IHistoricalDataProvider
{
    private static readonly string _connectorVersion = typeof(MassiveHistoricalDataProvider).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown";

    private readonly HttpClient _http;
    private readonly MassiveOptions _options;
    private readonly ISecretProvider _secrets;
    private readonly IProviderCodes _codes;
    private readonly IClock _clock;
    private readonly CallPacer _pacer;
    private readonly Uri _baseAddress;

    /// <summary>
    /// Creates the connector as a plugin, from its settings (section <c>Njord:Plugins:massive</c>);
    /// <paramref name="http"/> is owned by the process.
    /// </summary>
    /// <exception cref="ArgumentException">A setting is malformed.</exception>
    public MassiveHistoricalDataProvider(
        HttpClient http,
        IPluginSettings settings,
        ISecretProvider secrets,
        IProviderCodes codes,
        IClock clock)
        : this(http, MassiveSettings.Read(settings), secrets, codes, clock)
    {
    }

    /// <summary>Creates the connector with its options; <paramref name="http"/> is owned by the caller.</summary>
    internal MassiveHistoricalDataProvider(
        HttpClient http,
        MassiveOptions options,
        ISecretProvider secrets,
        IProviderCodes codes,
        IClock clock)
    {
        ArgumentNullException.ThrowIfNull(options);
        _http = http;
        _options = options;
        _secrets = secrets;
        _codes = codes;
        _clock = clock;
        _pacer = new CallPacer(options.CallsPerMinute);
        _baseAddress = options.BaseAddress.AbsoluteUri.EndsWith('/') ? options.BaseAddress : new Uri($"{options.BaseAddress.AbsoluteUri}/");
    }

    /// <inheritdoc />
    public DataSource Source
        => _options.Source;

    /// <inheritdoc />
    public TimeSpanNs SettlingDelay
        => _options.SettlingDelay;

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

        var apiKey = await _secrets.FindSecretAsync(_options.ApiKeySecret, cancellationToken);
        if (apiKey is null)
        {
            var message = $"No API key for Massive: add the secret '{_options.ApiKeySecret}' to the secrets of Njord.";
            return new ProviderResponse<TEvent>(new ProviderFailure(ProviderFailureReason.Unauthorized, message));
        }

        var retrievedAt = _clock.Now;
        var fetchedDays = new List<FetchedDay<TEvent>>();
        foreach (var run in RunsOfSameCode(series.Instrument, days))
        {
            if (run.Code is null)
            {
                var message = $"No Massive ticker for {series.Instrument} from {run.Days.First} to {run.Days.Last}.";
                return new ProviderResponse<TEvent>(new ProviderFailure(ProviderFailureReason.NotCovered, message));
            }

            var firstPage = dataset.FirstPage(run.Code, series, DayRange.StartOf(run.Days.First), DayRange.StartOf(run.Days.Last.AddDays(1)));
            var fetched = await FetchAllPagesAsync(dataset, series, new Uri(_baseAddress, firstPage), apiKey, cancellationToken);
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
                return new ProviderResponse<TEvent>(Unreadable(exception));
            }
        }

        var provenance = new DataProvenance(Source, $"massive:{dataset.Name}", retrievedAt, _connectorVersion);
        return new ProviderResponse<TEvent>(provenance, fetchedDays);
    }

    private List<CodeRun> RunsOfSameCode(InstrumentId instrument, DayRange days)
    {
        var runs = new List<CodeRun>();
        foreach (var day in days.Days)
        {
            var code = _codes.FindCode(instrument, Source, day);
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
            if (Uri.Compare(page, _baseAddress, UriComponents.SchemeAndServer, UriFormat.Unescaped, StringComparison.OrdinalIgnoreCase) != 0)
            {
                var message = $"Massive sent the next page to another server, {page.Host}: the API key is not sent there.";
                return new FetchedEvents<TEvent>(new ProviderFailure(ProviderFailureReason.Unavailable, message));
            }

            await WaitForTurnAsync(cancellationToken);
            using var request = new HttpRequestMessage(HttpMethod.Get, page);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
            HttpResponseMessage response;
            try
            {
                response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            }
            catch (HttpRequestException exception)
            {
                return new FetchedEvents<TEvent>(Unreachable(exception.Message));
            }
            catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return new FetchedEvents<TEvent>(Unreachable("no answer in time"));
            }

            using (response)
            {
                if (!response.IsSuccessStatusCode)
                {
                    var body = await response.Content.ReadAsStringAsync(cancellationToken);
                    return new FetchedEvents<TEvent>(MassiveFailures.FromStatus(response.StatusCode, body));
                }

                try
                {
                    await using var content = await response.Content.ReadAsStreamAsync(cancellationToken);
                    using var document = await JsonDocument.ParseAsync(content, cancellationToken: cancellationToken);
                    var read = dataset.ReadPage(document.RootElement, series);
                    events.AddRange(read.Events);
                    page = read.NextPage;
                }
                catch (Exception exception) when (exception is JsonException or InvalidDataException or FormatException or OverflowException or ArgumentException)
                {
                    // Data of the vendor that breaks the documentation or a rule of the domain (a bar whose high is
                    // under its low): an expected failure of the source, not a bug of Njord.
                    return new FetchedEvents<TEvent>(Unreadable(exception));
                }
            }
        }

        return new FetchedEvents<TEvent>(events);
    }

    private async Task WaitForTurnAsync(CancellationToken cancellationToken)
    {
        var wait = _pacer.Reserve(_clock.Now);
        if (wait > TimeSpanNs.Zero)
        {
            await Task.Delay(wait.ToTimeSpan(), cancellationToken);
        }
    }

    private static ProviderFailure Unreachable(string reason)
        => new(ProviderFailureReason.Unavailable, $"Massive cannot be reached: {reason}.");

    private static ProviderFailure Unreadable(Exception exception)
        => new(ProviderFailureReason.Unavailable, $"Massive returned data Njord cannot read: {exception.Message}");

    #endregion
}
