using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Njord.Bus;
using Njord.Bus.Sockets;
using Njord.Data;
using Njord.Data.History;
using Njord.Data.Rates;
using Njord.Domain.MarketData;
using Njord.Domain.Time;
using Njord.Platform;
using Njord.Plugins;
using Njord.Reference;
using Njord.Reference.CorporateActions;
using Njord.Scripting;
using Njord.Storage;
using Njord.Storage.Backends;
using Njord.Storage.MarketData;
using Njord.Strategies;
using Njord.Strategies.Library;

namespace Njord.Host;

/// <summary>
/// Composes the Host process from the extension classes of its projects: the time, the router of the bus, the market
/// data history and the instrument reference in the data folder (architecture §7.1), the secrets file and the plugins. Nothing is created on disk
/// before it is needed. The container is checked when built: a missing service stops the Host at once.
/// </summary>
public static class HostComposition
{
    /// <summary>The name of the Host in the manifests of the plugins.</summary>
    public const string Process = "Host";

    /// <summary>Section of the bus router.</summary>
    public const string BusSection = "Njord:Bus";

    /// <summary>Section of the data: data folder, secrets file, folder of the strategies.</summary>
    public const string DataSection = "Njord:Data";

    /// <summary>Section of the instrument reference: market rules and trading calendars.</summary>
    public const string ReferenceSection = "Njord:Reference";

    /// <summary>Section of the backtest processes.</summary>
    public const string BacktestSection = "Njord:Backtest";

    /// <summary>The rules of the markets shipped with Njord, which every other source of configuration can override.</summary>
    private const string MarketRulesFile = "market-rules.json";

    /// <summary>The contracts of the installation: every process must declare exactly these to join the bus.</summary>
    public static BusCatalogSet Catalogs { get; } = new([Njord.Contracts.BusContractCatalog.Identity]);

    /// <summary>Creates the builder of the Host, configured from <paramref name="args"/>, appsettings.json and the environment.</summary>
    public static HostApplicationBuilder CreateBuilder(string[] args)
        => CreateBuilder(args, []);

    /// <summary>
    /// Creates the builder of the Host, configured from <paramref name="args"/>, appsettings.json, the environment, then
    /// <paramref name="settings"/>, which win. The settings are known before the plugins register their services.
    /// The market rules come first, so that any of these can change one. appsettings.json is the one beside the Host, whatever folder it is started from.
    /// </summary>
    public static HostApplicationBuilder CreateBuilder(string[] args, IEnumerable<KeyValuePair<string, string?>> settings)
    {
        var builder = Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            Args = args,
            ContentRootPath = AppContext.BaseDirectory,
        });
        builder.Configuration.AddInMemoryCollection(settings);
        builder.Configuration.Sources.Insert(0, new JsonConfigurationSource { Path = MarketRulesFile, FileProvider = builder.Environment.ContentRootFileProvider });
        builder.ConfigureContainer(new DefaultServiceProviderFactory(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true }));
        var data = builder.Configuration.GetSection(DataSection);
        builder.Services
            .AddSystemTime()
            .AddSocketBusRouter(builder.Configuration.GetSection(BusSection), Catalogs)
            .AddParquetMarketDataStore(data)
            .AddJsonReferenceDataStore(data)
            .AddJsonRateCurveStore(data)
            .AddInstrumentReference()
            .AddMarketRules(builder.Configuration.GetSection(ReferenceSection))
            .AddFileSecrets(data)
            .AddSharedHttpClient()
            .AddMarketDataHistory(data)
            .AddRateCurves(data)
            .AddStrategyFiles(data)
            .AddStrategyCompiler()
            .AddStrategyLibrary()
            .AddPlugins(builder.Configuration, Process);
        builder.Services.AddHostedService<BusRouterService>();
        builder.Services.AddHostedService<PluginReportService>();
        builder.Services.AddSingleton<HistoryLoadPlanner>();
        builder.Services.AddHostedService<HistoryLoadService>();
        builder.Services.AddHostedService<InstrumentReferenceService>();
        builder.Services.AddSingleton<CorporateActionUpdateRunner>();
        builder.Services.AddHostedService<CorporateActionService>();
        builder.Services.AddHostedService<RateCurveUpdateService>();
        builder.Services.Configure<BacktestWorkerOptions>(builder.Configuration.GetSection(BacktestSection));
        builder.Services.AddSingleton(CreateLauncher);
        builder.Services.AddHostedService<BacktestService>();
        return builder;
    }

    /// <summary>The full path of the data folder of <paramref name="host"/>, and its store.</summary>
    public static (string Folder, IMarketDataStore Store) DataOf(IHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        var folder = Path.GetFullPath(host.Services.GetRequiredService<IOptions<MarketDataStoreOptions>>().Value.FolderOrDefault());
        return (folder, host.Services.GetRequiredService<IMarketDataStore>());
    }

    /// <summary>The import of instruments of <paramref name="host"/>, and the day it is, by its clock.</summary>
    public static (InstrumentImport Import, DateOnly Today) ImportOf(IHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        var today = DayRange.DayOf(host.Services.GetRequiredService<IClock>().Now);
        return (host.Services.GetRequiredService<InstrumentImport>(), today);
    }

    /// <summary>The update of corporate actions of <paramref name="host"/>, its reference, and the day it is, by its clock.</summary>
    public static (CorporateActionUpdate Update, InstrumentReference Reference, DateOnly Today) CorporateActionsOf(IHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        var today = DayRange.DayOf(host.Services.GetRequiredService<IClock>().Now);
        return (host.Services.GetRequiredService<CorporateActionUpdate>(), host.Services.GetRequiredService<InstrumentReference>(), today);
    }

    /// <summary>The update of the rate curves of <paramref name="host"/>.</summary>
    public static RateCurveUpdate RateCurvesOf(IHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        return host.Services.GetRequiredService<RateCurveUpdate>();
    }

    /// <summary>The strategies of the user of <paramref name="host"/>.</summary>
    public static StrategyLibrary StrategiesOf(IHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        return host.Services.GetRequiredService<StrategyLibrary>();
    }

    /// <summary>What runs the backtests of <paramref name="host"/>, each in a process.</summary>
    internal static BacktestWorkerLauncher BacktestsOf(IHost host)
        => host.Services.GetRequiredService<BacktestWorkerLauncher>();

    /// <summary>The plugins <paramref name="host"/> left out, and why, for a command that has no log.</summary>
    public static IReadOnlyList<PluginLoadFailure> PluginFailuresOf(IHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        return host.Services.GetRequiredService<PluginLoadReport>().Failures;
    }

    /// <summary>A store of Parquet files in <paramref name="folder"/>, out of any Host, such as the target of a migration.</summary>
    public static IMarketDataStore CreateStore(string folder)
        => new ParquetMarketDataStore(new LocalDiskBackend(folder));

    /// <summary>
    /// The launcher of the Workers, which receive the data folder and the market rules of the Host, so that both always
    /// use the same; no secret is given to them.
    /// </summary>
    private static BacktestWorkerLauncher CreateLauncher(IServiceProvider provider)
    {
        var configuration = provider.GetRequiredService<IConfiguration>()
            .GetSection(ReferenceSection)
            .AsEnumerable()
            .Where(setting => setting.Value is not null)
            .ToDictionary(setting => setting.Key, setting => setting.Value);
        var folder = provider.GetRequiredService<IOptions<MarketDataStoreOptions>>().Value.FolderOrDefault();
        configuration[$"{DataSection}:Folder"] = Path.GetFullPath(folder);
        return new BacktestWorkerLauncher(provider.GetRequiredService<IOptions<BacktestWorkerOptions>>().Value.WorkerPathOrDefault(), configuration);
    }
}
