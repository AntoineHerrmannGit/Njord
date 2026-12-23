using System.Runtime.Loader;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Njord.Composition;
using Njord.Data.History;
using Njord.Data.Rates;
using Njord.Data.Sources;
using Njord.Domain.MarketData;
using Njord.Plugins;

namespace Njord.Host.Tests;

public sealed class HostCompositionTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("njord-host-history-").FullName;

    public void Dispose()
        => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Massive_connector_is_loaded_as_a_plugin_with_its_settings()
    {
        // Given a Host whose configuration lifts the call limit of Massive
        using var host = BuildHost(("Njord:Plugins:massive:CallsPerMinute", "unlimited"));

        // When the history looks for the provider of Massive
        var providers = host.Services.GetRequiredService<IServiceFactory<DataSource, IHistoricalDataProvider>>();

        // Then Massive serves it, created in the context of its plugin
        Assert.True(providers.TryGet(new DataSource("MASSIVE"), out var provider));
        Assert.Equal("plugin:massive", AssemblyLoadContext.GetLoadContext(provider.GetType().Assembly)!.Name);
        Assert.Empty(host.Services.GetRequiredService<PluginLoadReport>().Failures);
        Assert.NotNull(host.Services.GetRequiredService<HistoricalDataService>());
    }

    [Fact]
    public void Default_rate_curves_shipped_have_a_provider()
    {
        // Given a Host with the settings and the plugins shipped
        using var host = BuildHost();

        // When the curves meant by the euro and the dollar are looked for among the providers
        var providers = host.Services.GetRequiredService<IServiceFactory<RateCurveId, IRateCurveProvider>>();
        var reader = host.Services.GetRequiredService<RateCurveReader>();

        // Then each has one, from the plugin of the official rates
        foreach (var currency in new[] { "EUR", "USD" })
        {
            Assert.True(providers.TryGet(reader.DefaultCurveOf(new Domain.Instruments.Currency(currency))!.Value, out var provider));
            Assert.Equal("plugin:official-rates", AssemblyLoadContext.GetLoadContext(provider.GetType().Assembly)!.Name);
        }
    }

    [Fact]
    public void Malformed_setting_leaves_the_connector_out_and_the_host_composes()
    {
        // Given a Host whose configuration gives Massive a plain http address
        using var host = BuildHost(("Njord:Plugins:massive:BaseAddress", "http://api.massive.com"));

        // When the history looks for its providers
        var providers = host.Services.GetRequiredService<IServiceFactory<DataSource, IHistoricalDataProvider>>();

        // Then the connector is left out, saying why
        Assert.Empty(providers.Keys);
        var report = host.Services.GetRequiredService<PluginLoadReport>();
        Assert.Contains("https", Assert.Single(report.Failures).Reason, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Data_folder_and_secrets_come_from_the_configuration()
    {
        // Given a Host with its data folder and secrets file, and a series of a source that has no provider
        var dataFolder = Path.Combine(_folder, "data");
        using var host = BuildHost(("Njord:PluginsFolder", Path.Combine(_folder, "no-plugins")));

        // When the history is asked for a day it cannot fetch
        var history = host.Services.GetRequiredService<HistoricalDataService>();
        var series = new SeriesKey(new Domain.Instruments.InstrumentId(1), MarketDataType.Trades, new DataSource("MASSIVE"));
        var result = await history.GetAsync<Trade>(series, DayRange.StartOf(new DateOnly(2026, 12, 14)), DayRange.StartOf(new DateOnly(2026, 12, 15)), TestContext.Current.CancellationToken);

        // Then it says no provider serves it
        Assert.Equal(HistoryFailureReason.NoProvider, result.Failure!.Reason);

        // And a day written to the store lands in the configured folder
        var store = host.Services.GetRequiredService<IMarketDataStore>();
        var provenance = new DataProvenance(series.Source, "test", DayRange.StartOf(new DateOnly(2026, 12, 15)), "1.0.0");
        var day = new HistoryDay<Trade>(series, new DateOnly(2026, 12, 14), provenance, isComplete: true, ReadOnlyMemory<Trade>.Empty);
        await store.WriteDayAsync(day, TestContext.Current.CancellationToken);
        Assert.NotEmpty(Directory.EnumerateFiles(dataFolder, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public void Nothing_is_created_on_disk_before_the_history_is_needed()
    {
        // Given a Host configured with a data folder that does not exist
        using var host = BuildHost(("Njord:PluginsFolder", Path.Combine(_folder, "no-plugins")));

        // When the history service is built, as the Host does on start
        Assert.NotNull(host.Services.GetRequiredService<HistoricalDataService>());

        // Then the data folder is still left alone
        Assert.False(Directory.Exists(Path.Combine(_folder, "data")));
    }

    [Fact]
    public void Every_service_of_the_host_can_be_built()
    {
        // Given the Host as it ships
        using var host = BuildHost();

        // When its services that run are built, with all they depend on
        var running = host.Services.GetServices<IHostedService>().Select(service => service.GetType().Name);

        // Then each is there
        Assert.Equal(["BusRouterService", "PluginReportService", "HistoryLoadService", "InstrumentReferenceService", "CorporateActionService", "RateCurveUpdateService", "BacktestService"], running);
    }

    [Fact]
    public void Configuration_file_is_the_one_beside_the_host_whatever_the_current_folder()
    {
        // Given the Host as it ships
        // When it is composed
        var builder = HostComposition.CreateBuilder([]);

        // Then it reads the appsettings.json of its own folder, with the index option roots of Massive
        Assert.Equal(
            Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory),
            Path.TrimEndingDirectorySeparator(builder.Environment.ContentRootPath));
        Assert.Equal("SPX", builder.Configuration["Njord:Plugins:massive:IndexOptionRoots:SPXW"]);
    }

    [Fact]
    public void Missing_service_stops_the_host_when_it_is_built()
    {
        // Given a Host with a service whose dependency nobody registers
        var builder = HostComposition.CreateBuilder([], Settings());
        builder.Services.AddSingleton<ServiceWithAMissingDependency>();

        // When it is built
        var exception = Assert.Throws<AggregateException>(() => builder.Build());

        // Then it says which service cannot be built
        Assert.Contains(nameof(ServiceWithAMissingDependency), exception.Message, StringComparison.Ordinal);
    }

    private IHost BuildHost(params (string Key, string Value)[] settings)
        => HostComposition.CreateBuilder([], Settings(settings)).Build();

    private List<KeyValuePair<string, string?>> Settings(params (string Key, string Value)[] settings)
    {
        var values = new List<KeyValuePair<string, string?>>
        {
            new($"{HostComposition.DataSection}:Folder", Path.Combine(_folder, "data")),
            new($"{HostComposition.DataSection}:SecretsFile", Path.Combine(_folder, "secrets.json")),
        };
        values.AddRange(settings.Select(setting => new KeyValuePair<string, string?>(setting.Key, setting.Value)));
        return values;
    }
}
