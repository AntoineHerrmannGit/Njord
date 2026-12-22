using Microsoft.Extensions.DependencyInjection;
using Njord.Composition;
using Njord.Domain.MarketData;
using Njord.Reference.CorporateActions;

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
}
