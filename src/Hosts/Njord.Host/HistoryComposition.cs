using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Njord.Data.Caching;
using Njord.Data.History;
using Njord.Data.Sources;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Time;
using Njord.Platform.Secrets;
using Njord.Security.Secrets;
using Njord.Storage.Backends;
using Njord.Storage.MarketData;

namespace Njord.Host;

/// <summary>
/// Composes the market data history of the Host (architecture §7.1): the Parquet store in the data folder, the secrets
/// file, the code table, and the historical data providers of the plugins. Built when first needed, from the final
/// configuration: nothing is created on disk before. The loads asked for on the bus run in the Host, its only writer.
/// </summary>
internal static class HistoryComposition
{
    public static void AddMarketDataHistory(HostApplicationBuilder builder)
    {
        builder.Services.Configure<DataOptions>(builder.Configuration.GetSection(DataOptions.Section));
        builder.Services.AddSingleton<IStorageBackend>(services => new LocalDiskBackend(DataOptionsOf(services).FolderOrDefault()));
        builder.Services.AddSingleton<IMarketDataStore, ParquetMarketDataStore>();
        builder.Services.AddSingleton<IMarketDataCache, NoMarketDataCache>();
        builder.Services.AddSingleton<ISecretProvider>(services => new FileSecretProvider(DataOptionsOf(services).SecretsFileOrDefault()));
        builder.Services.AddSingleton<IProviderCodes>(services => new FixedProviderCodes(DataOptionsOf(services).ProviderCodes.Select(ToProviderCode)));
        builder.Services.AddSingleton(_ => new HttpClient(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(15) }));
        builder.Services.AddSingleton<HostPlugins>();
        builder.Services.AddSingleton(services => new HistoricalDataService(
            services.GetRequiredService<IMarketDataStore>(),
            services.GetRequiredService<HostPlugins>().HistoricalDataProviders,
            services.GetRequiredService<IMarketDataCache>(),
            services.GetRequiredService<IClock>()));
        builder.Services.AddHostedService<PluginReportService>();
        builder.Services.AddHostedService<HistoryLoadService>();
    }

    private static DataOptions DataOptionsOf(IServiceProvider services)
        => services.GetRequiredService<IOptions<DataOptions>>().Value;

    private static ProviderCode ToProviderCode(ProviderCodeOptions options)
        => new(new DataSource(options.Source), new InstrumentId(options.Instrument), options.Code);
}
