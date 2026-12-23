using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Njord.Backtest.Results;
using Njord.Data.History;
using Njord.Data.Rates;
using Njord.Reference;
using Njord.Reference.CorporateActions;
using Njord.Storage.Backends;
using Njord.Storage.MarketData;
using Njord.Storage.Rates;
using Njord.Storage.Reference;
using Njord.Storage.Runs;
using Njord.Storage.Strategies;
using Njord.Strategies.Library;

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
        AddDataFolder(services, section);
        services.AddSingleton<IMarketDataStore, ParquetMarketDataStore>();
        return services;
    }

    /// <summary>
    /// Registers the <see cref="IReferenceDataStore"/> and the <see cref="ICorporateActionStore"/> of JSON files under <c>reference/</c> in the data folder named in
    /// <paramref name="section"/>; nothing is created on disk before the first instrument registered.
    /// </summary>
    /// <param name="services">The services of the process.</param>
    /// <param name="section">The section <c>Njord:Data</c> of the configuration.</param>
    public static IServiceCollection AddJsonReferenceDataStore(this IServiceCollection services, IConfiguration section)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(section);
        AddDataFolder(services, section);
        services.AddSingleton<IReferenceDataStore, JsonReferenceDataStore>();
        services.AddSingleton<ICorporateActionStore, JsonCorporateActionStore>();
        return services;
    }

    /// <summary>
    /// Registers the <see cref="IRateCurveStore"/> of JSON files under <c>rates/</c> in the data folder named in
    /// <paramref name="section"/>; nothing is created on disk before the first curve saved.
    /// </summary>
    /// <param name="services">The services of the process.</param>
    /// <param name="section">The section <c>Njord:Data</c> of the configuration.</param>
    public static IServiceCollection AddJsonRateCurveStore(this IServiceCollection services, IConfiguration section)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(section);
        AddDataFolder(services, section);
        services.AddSingleton<IRateCurveStore, JsonRateCurveStore>();
        return services;
    }

    /// <summary>
    /// Registers the <see cref="IBacktestRunStore"/> of one folder per backtest under <c>runs/</c> in the data folder
    /// named in <paramref name="section"/>; nothing is created on disk before the first backtest saved.
    /// </summary>
    /// <param name="services">The services of the process.</param>
    /// <param name="section">The section <c>Njord:Data</c> of the configuration.</param>
    public static IServiceCollection AddBacktestRunStore(this IServiceCollection services, IConfiguration section)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(section);
        AddDataFolder(services, section);
        services.AddSingleton<IBacktestRunStore, FolderBacktestRunStore>();
        return services;
    }

    /// <summary>
    /// Registers the <see cref="IStrategyFiles"/> of the folder of the strategies named in <paramref name="section"/>;
    /// nothing is created on disk, ever: their author does.
    /// </summary>
    /// <param name="services">The services of the process.</param>
    /// <param name="section">The section <c>Njord:Data</c> of the configuration.</param>
    public static IServiceCollection AddStrategyFiles(this IServiceCollection services, IConfiguration section)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(section);
        AddDataFolder(services, section);
        services.AddSingleton<IStrategyFiles>(provider
            => new FolderStrategyFiles(provider.GetRequiredService<IOptions<MarketDataStoreOptions>>().Value.StrategiesFolderOrDefault()));
        return services;
    }

    /// <summary>The data folder, shared by the stores: its settings and its disk, registered once.</summary>
    private static void AddDataFolder(IServiceCollection services, IConfiguration section)
    {
        if (services.Any(service => service.ServiceType == typeof(IStorageBackend)))
        {
            return;
        }

        services.Configure<MarketDataStoreOptions>(section);
        services.AddSingleton<IStorageBackend>(provider
            => new LocalDiskBackend(provider.GetRequiredService<IOptions<MarketDataStoreOptions>>().Value.FolderOrDefault()));
    }
}
