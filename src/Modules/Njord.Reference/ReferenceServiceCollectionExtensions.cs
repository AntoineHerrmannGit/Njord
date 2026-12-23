using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Njord.Composition;
using Njord.Domain.MarketData;
using Njord.Reference.CorporateActions;
using Njord.Reference.MarketRules;

namespace Njord.Reference;

/// <summary>Registers the services of the instrument reference.</summary>
public static class ReferenceServiceCollectionExtensions
{
    /// <summary>
    /// Registers the <see cref="InstrumentReference"/> of the process, also as its <see cref="IInstrumentResolver"/>,
    /// the <see cref="InstrumentImport"/> from the <see cref="IReferenceDataProvider"/> registered by the connectors, and
    /// the <see cref="CorporateActionUpdate"/> from their <see cref="ICorporateActionProvider"/>. The process also
    /// registers an <see cref="IReferenceDataStore"/>, an <see cref="ICorporateActionStore"/> and a clock.
    /// </summary>
    public static IServiceCollection AddInstrumentReference(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddSingleton<InstrumentReference>();
        services.AddSingleton<IInstrumentResolver>(provider => provider.GetRequiredService<InstrumentReference>());
        services.AddKeyedServiceFactory<DataSource, IReferenceDataProvider>();
        services.AddSingleton<InstrumentImport>();
        services.AddKeyedServiceFactory<DataSource, ICorporateActionProvider>();
        services.AddSingleton<CorporateActionUpdate>();
        return services;
    }

    /// <summary>
    /// Registers the <see cref="InstrumentDefinitionReader"/>, which completes the instruments of the reference with the
    /// market rules and calendars of <paramref name="section"/> (<c>Njord:Reference</c>).
    /// </summary>
    public static IServiceCollection AddMarketRules(this IServiceCollection services, IConfiguration section)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(section);
        services.Configure<MarketRuleOptions>(section);
        services.AddSingleton(provider => new InstrumentDefinitionReader(
            provider.GetRequiredService<InstrumentReference>(),
            new MarketRuleBook(provider.GetRequiredService<IOptions<MarketRuleOptions>>())));
        return services;
    }
}
