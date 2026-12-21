using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Njord.Composition;

/// <summary>Registers the shared pieces of composition.</summary>
public static class CompositionServiceCollectionExtensions
{
    /// <summary>
    /// Registers the <see cref="IServiceFactory{TKey, TService}"/> of the port <typeparamref name="TService"/>, built
    /// from every <typeparamref name="TService"/> registered; registering it twice keeps one.
    /// </summary>
    public static IServiceCollection AddKeyedServiceFactory<TKey, TService>(this IServiceCollection services)
        where TKey : notnull
        where TService : IKeyedService<TKey>
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddSingleton<IServiceFactory<TKey, TService>, KeyedServiceFactory<TKey, TService>>();
        return services;
    }
}
