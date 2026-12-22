using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Njord.Composition;
using Njord.Data.Adjustment;
using Njord.Data.Caching;
using Njord.Data.History;
using Njord.Data.Rates;
using Njord.Data.Sources;
using Njord.Domain.MarketData;
using Njord.Domain.Time;
using Njord.Reference;
using Njord.Reference.CorporateActions;

namespace Njord.Data;

/// <summary>Registers the services of the market data module.</summary>
public static class DataServiceCollectionExtensions
{
    /// <summary>
    /// Registers the market data history (architecture §7.1): <see cref="HistoricalDataService"/>, its reading
    /// adjusted for corporate actions (<see cref="AdjustedHistoryReader"/>), the codes of the
    /// providers read from the instrument reference, no cache unless another one is registered, and the factory that
    /// picks the <see cref="IHistoricalDataProvider"/> of a source among those registered by the connectors. The
    /// process also registers an <see cref="IMarketDataStore"/>, an <see cref="ICorporateActionStore"/>, the instrument reference and a clock.
    /// </summary>
    /// <param name="services">The services of the process.</param>
    /// <param name="section">The section <c>Njord:Data</c> of the configuration.</param>
    public static IServiceCollection AddMarketDataHistory(this IServiceCollection services, IConfiguration section)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(section);
        services.Configure<MarketTimeZoneOptions>(section);
        services.TryAddSingleton<IMarketDataCache, NoMarketDataCache>();
        services.AddSingleton<IProviderCodes, ReferenceProviderCodes>();
        services.AddKeyedServiceFactory<DataSource, IHistoricalDataProvider>();
        services.AddSingleton<HistoricalDataService>();
        services.AddSingleton(provider => new AdjustedHistoryReader(
            provider.GetRequiredService<HistoricalDataService>(),
            provider.GetRequiredService<IMarketDataStore>(),
            provider.GetRequiredService<ICorporateActionStore>(),
            new MarketTimeZones(provider.GetRequiredService<IOptions<MarketTimeZoneOptions>>(), provider.GetRequiredService<InstrumentReference>()),
            provider.GetRequiredService<IClock>()));
        return services;
    }

    /// <summary>
    /// Registers the <see cref="RateCurveReader"/>, with the default curve of each currency, and the
    /// <see cref="RateCurveUpdate"/> from the <see cref="IRateCurveProvider"/> registered by the connectors. The process also registers
    /// an <see cref="IRateCurveStore"/> and a clock.
    /// </summary>
    /// <param name="services">The services of the process.</param>
    /// <param name="section">The section <c>Njord:Data</c> of the configuration.</param>
    public static IServiceCollection AddRateCurves(this IServiceCollection services, IConfiguration section)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(section);
        services.Configure<RateCurveOptions>(section);
        services.AddKeyedServiceFactory<RateCurveId, IRateCurveProvider>();
        services.AddSingleton<RateCurveReader>();
        services.AddSingleton<RateCurveUpdate>();
        return services;
    }
}
