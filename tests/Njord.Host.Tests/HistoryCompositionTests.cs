using System.Runtime.Loader;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Njord.Data.History;
using Njord.Domain.MarketData;

namespace Njord.Host.Tests;

public sealed class HistoryCompositionTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("njord-host-history-").FullName;

    public void Dispose()
        => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Massive_connector_is_loaded_as_a_plugin_with_its_settings()
    {
        // Given a Host whose configuration lifts the call limit of Massive
        using var host = BuildHost(("Njord:Plugins:massive:CallsPerMinute", "unlimited"));

        // When its plugins are loaded
        var plugins = host.Services.GetRequiredService<HostPlugins>();

        // Then Massive serves the history, created in the context of its plugin
        var provider = Assert.Single(plugins.HistoricalDataProviders);
        Assert.Equal(new DataSource("MASSIVE"), provider.Source);
        Assert.Equal("plugin:massive", AssemblyLoadContext.GetLoadContext(provider.GetType().Assembly)!.Name);
        Assert.Empty(plugins.Report.Failures);
        Assert.Empty(plugins.Failed);
        Assert.NotNull(host.Services.GetRequiredService<HistoricalDataService>());
    }

    [Fact]
    public void Malformed_setting_leaves_the_connector_out_and_the_host_composes()
    {
        // Given a Host whose configuration gives Massive a plain http address
        using var host = BuildHost(("Njord:Plugins:massive:BaseAddress", "http://api.massive.com"));

        // When its plugins are loaded
        var plugins = host.Services.GetRequiredService<HostPlugins>();

        // Then the connector is left out, saying why
        Assert.Empty(plugins.HistoricalDataProviders);
        Assert.Contains("https", Assert.Single(plugins.Failed), StringComparison.Ordinal);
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

    private IHost BuildHost(params (string Key, string Value)[] settings)
    {
        var builder = HostComposition.CreateBuilder([]);
        var values = new List<KeyValuePair<string, string?>>
        {
            new($"{DataOptions.Section}:Folder", Path.Combine(_folder, "data")),
            new($"{DataOptions.Section}:SecretsFile", Path.Combine(_folder, "secrets.json")),
        };
        values.AddRange(settings.Select(setting => new KeyValuePair<string, string?>(setting.Key, setting.Value)));
        builder.Configuration.AddInMemoryCollection(values);
        return builder.Build();
    }
}
