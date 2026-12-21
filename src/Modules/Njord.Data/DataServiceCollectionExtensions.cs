using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Njord.Composition;
using Njord.Data.Caching;
using Njord.Data.History;
using Njord.Data.Sources;
using Njord.Domain.MarketData;

namespace Njord.Data;

/// <summary>Registers the services of the market data module.</summary>
public static class DataServiceCollectionExtensions
{
    /// <summary>
    /// Registers the market data history (architecture §7.1): <see cref="HistoricalDataService"/>, the codes of the
    /// providers read from the instrument reference, no cache unless another one is registered, and the factory that
    /// picks the <see cref="IHistoricalDataProvider"/> of a source among those registered by the connectors. The
    /// process also registers an <see cref="IMarketDataStore"/>, the instrument reference and a clock.
    /// </summary>
    /// <param name="services">The services of the process.</param>
    public static IServiceCollection AddMarketDataHistory(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddSingleton<IMarketDataCache, NoMarketDataCache>();
        services.AddSingleton<IProviderCodes, ReferenceProviderCodes>();
        services.AddKeyedServiceFactory<DataSource, IHistoricalDataProvider>();
        services.AddSingleton<HistoricalDataService>();
        return services;
    }
}
