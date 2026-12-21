using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Njord.Data.History;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Time;
using Njord.Host;

namespace Njord.Business.Tests.MarketData;

/// <summary>
/// The Host of the desk downloads the history through the connectors found in its plugins folder, with the key of the
/// user's secrets file and the tickers of its configuration, and keeps it in its data folder across restarts.
/// </summary>
public sealed class DeskHistoryTests : IDisposable
{
    private static readonly InstrumentId _apple = new(1842);
    private static readonly SeriesKey _appleMinutes = new(_apple, MarketDataType.Bars(BarPeriod.OneMinute), new DataSource("MASSIVE"));
    private static readonly DateOnly _monday = new(2026, 12, 14);
    private static readonly DateOnly _friday = new(2026, 12, 18);

    private readonly string _folder = Directory.CreateTempSubdirectory("njord-desk-").FullName;
    private readonly ReplayClock _clock = new(DayRange.StartOf(_friday.AddDays(1)) + TimeSpanNs.FromSeconds(9 * 3_600));
    private readonly MassiveStub _massive = new();
    private readonly HttpClient _http;

    public DeskHistoryTests()
    {
        _http = new HttpClient(_massive);
    }

    public void Dispose()
    {
        _http.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task Week_loaded_through_the_massive_plugin_is_kept_across_a_restart_of_the_host()
    {
        // Given the desk's key of Massive in the user's secrets file, Apple's ticker in the configuration,
        // and Apple's opening bar published every day of the week
        await File.WriteAllTextAsync(Path.Combine(_folder, "secrets.json"), """{ "massive.api_key": "free-plan-key" }""", TestContext.Current.CancellationToken);
        foreach (var day in new DayRange(_monday, _friday).Days)
        {
            _massive.PublishBar((DayRange.StartOf(day) + TimeSpanNs.FromSeconds((14 * 3_600) + (30 * 60))).Nanoseconds / 1_000_000, 250m);
        }

        // When a researcher reads the week, the Host restarts, and the week is read again
        int firstReading;
        using (var host = StartHost())
        {
            firstReading = await CountBarsAsync(host);
        }

        int afterRestart;
        using (var host = StartHost())
        {
            afterRestart = await CountBarsAsync(host);
        }

        // Then Massive was called once, and the week was read from the data folder after the restart
        Assert.Equal(5, firstReading);
        Assert.Equal(5, afterRestart);
        Assert.Equal(1, _massive.Calls);
        Assert.Equal(5, Directory.GetFiles(Path.Combine(_folder, "data", "marketdata", "bars-1m", "MASSIVE", "1842", "2026")).Length);
    }

    private IHost StartHost()
    {
        var builder = HostComposition.CreateBuilder([]);
        builder.Configuration.AddInMemoryCollection([
            new KeyValuePair<string, string?>("Njord:Data:Folder", Path.Combine(_folder, "data")),
            new KeyValuePair<string, string?>("Njord:Data:SecretsFile", Path.Combine(_folder, "secrets.json")),
            new KeyValuePair<string, string?>("Njord:Data:ProviderCodes:0:Source", "MASSIVE"),
            new KeyValuePair<string, string?>("Njord:Data:ProviderCodes:0:Instrument", "1842"),
            new KeyValuePair<string, string?>("Njord:Data:ProviderCodes:0:Code", "AAPL")]);
        builder.Services.AddSingleton<IClock>(_clock);
        builder.Services.AddSingleton(_http);
        return builder.Build();
    }

    private static async Task<int> CountBarsAsync(IHost host)
    {
        var history = host.Services.GetRequiredService<HistoricalDataService>();
        var result = await history.GetAsync<Bar>(
            _appleMinutes, DayRange.StartOf(_monday), DayRange.StartOf(_friday.AddDays(1)), TestContext.Current.CancellationToken);
        Assert.True(result.IsSuccess, result.Failure?.ProviderFailure?.Message ?? result.Failure?.Reason.ToString());
        var count = 0;
        await foreach (var day in result.Days.WithCancellation(TestContext.Current.CancellationToken))
        {
            count += day.Events.Length;
        }

        return count;
    }
}
