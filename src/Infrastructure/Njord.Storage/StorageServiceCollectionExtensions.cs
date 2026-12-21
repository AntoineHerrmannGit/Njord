using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Njord.Data.History;
using Njord.Storage.Backends;
using Njord.Storage.MarketData;

namespace Njord.Storage;

/// <summary>Registers the stores of the process.</summary>
public static class StorageServiceCollectionExtensions
{
    /// <summary>
    /// Registers the <see cref="IMarketDataStore"/> of Parquet files (docs/05-format-market-data.md) in the folder named
    /// in <paramref name="section"/>; nothing is created on disk before the first day written.
    /// </summary>
    /// <param name="services">The services of the process.</param>
    /// <param name="section">The section <c>Njord:Data</c> of the configuration.</param>
    public static IServiceCollection AddParquetMarketDataStore(this IServiceCollection services, IConfiguration section)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(section);
        services.Configure<MarketDataStoreOptions>(section);
        services.AddSingleton<IStorageBackend>(provider
            => new LocalDiskBackend(provider.GetRequiredService<IOptions<MarketDataStoreOptions>>().Value.FolderOrDefault()));
        services.AddSingleton<IMarketDataStore, ParquetMarketDataStore>();
        return services;
    }
}
