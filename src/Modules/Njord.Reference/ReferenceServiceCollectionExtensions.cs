using Microsoft.Extensions.DependencyInjection;
using Njord.Composition;
using Njord.Domain.MarketData;

namespace Njord.Reference;

/// <summary>Registers the services of the instrument reference.</summary>
public static class ReferenceServiceCollectionExtensions
{
    /// <summary>
    /// Registers the <see cref="InstrumentReference"/> of the process, also as its <see cref="IInstrumentResolver"/>,
    /// and the <see cref="InstrumentImport"/> from the <see cref="IReferenceDataProvider"/> registered by the
    /// connectors. The process also registers an <see cref="IReferenceDataStore"/>.
    /// </summary>
    public static IServiceCollection AddInstrumentReference(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddSingleton<InstrumentReference>();
        services.AddSingleton<IInstrumentResolver>(provider => provider.GetRequiredService<InstrumentReference>());
        services.AddKeyedServiceFactory<DataSource, IReferenceDataProvider>();
        services.AddSingleton<InstrumentImport>();
        return services;
    }
}
