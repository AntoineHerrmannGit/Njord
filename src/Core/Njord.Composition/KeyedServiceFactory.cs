using System.Diagnostics.CodeAnalysis;

namespace Njord.Composition;

/// <summary>
/// The services of a port, by key; two services with the same key are a composition bug. Registered by
/// <see cref="CompositionServiceCollectionExtensions.AddKeyedServiceFactory{TKey, TService}"/>; public for the tests and
/// tools that compose by hand.
/// </summary>
public sealed class KeyedServiceFactory<TKey, TService> : IServiceFactory<TKey, TService>
    where TKey : notnull
    where TService : IKeyedService<TKey>
{
    private readonly Dictionary<TKey, TService> _servicesByKey = [];

    /// <summary>Indexes <paramref name="services"/> by their key.</summary>
    /// <exception cref="ArgumentException">Two services have the same key.</exception>
    public KeyedServiceFactory(IEnumerable<TService> services)
    {
        ArgumentNullException.ThrowIfNull(services);
        foreach (var service in services)
        {
            if (!_servicesByKey.TryAdd(service.Key, service))
            {
                throw new ArgumentException($"Two services of {typeof(TService).Name} have the key {service.Key}.", nameof(services));
            }
        }
    }

    /// <inheritdoc />
    public IReadOnlyCollection<TKey> Keys
        => _servicesByKey.Keys;

    /// <inheritdoc />
    public bool TryGet(TKey key, [MaybeNullWhen(false)] out TService service)
        => _servicesByKey.TryGetValue(key, out service);
}
