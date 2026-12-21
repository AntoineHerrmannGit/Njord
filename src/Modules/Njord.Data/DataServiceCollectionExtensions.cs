using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Njord.Composition;
using Njord.Data.Caching;
using Njord.Data.History;
using Njord.Data.Sources;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;

namespace Njord.Data;

/// <summary>Registers the services of the market data module.</summary>
public static class DataServiceCollectionExtensions
{
    /// <summary>
    /// Registers the market data history (architecture §7.1): <see cref="HistoricalDataService"/>, the code table read
    /// from <paramref name="section"/>, no cache unless another one is registered, and the factory that picks the
    /// <see cref="IHistoricalDataProvider"/> of a source among those registered by the connectors. The process also
    /// registers an <see cref="IMarketDataStore"/> and a clock.
    /// </summary>
    /// <param name="services">The services of the process.</param>
    /// <param name="section">The section <c>Njord:Data</c> of the configuration.</param>
    public static IServiceCollection AddMarketDataHistory(this IServiceCollection services, IConfiguration section)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(section);
        services.Configure<MarketDataHistoryOptions>(section);
        services.TryAddSingleton<IMarketDataCache, NoMarketDataCache>();
        services.AddSingleton<IProviderCodes>(provider => CodesOf(provider.GetRequiredService<IOptions<MarketDataHistoryOptions>>().Value));
        services.AddKeyedServiceFactory<DataSource, IHistoricalDataProvider>();
        services.AddSingleton<HistoricalDataService>();
        return services;
    }

    private static FixedProviderCodes CodesOf(MarketDataHistoryOptions options)
        => new(options.ProviderCodes.Select(ToProviderCode));

    private static ProviderCode ToProviderCode(ProviderCodeOptions options)
        => new(new DataSource(options.Source), new InstrumentId(options.Instrument), options.Code);
}
