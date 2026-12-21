using Microsoft.Extensions.DependencyInjection;

namespace Njord.Reference;

/// <summary>Registers the services of the instrument reference.</summary>
public static class ReferenceServiceCollectionExtensions
{
    /// <summary>
    /// Registers the <see cref="InstrumentReference"/> of the process, also as its <see cref="IInstrumentResolver"/>.
    /// The process also registers an <see cref="IReferenceDataStore"/>.
    /// </summary>
    public static IServiceCollection AddInstrumentReference(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddSingleton<InstrumentReference>();
        services.AddSingleton<IInstrumentResolver>(provider => provider.GetRequiredService<InstrumentReference>());
        return services;
    }
}
