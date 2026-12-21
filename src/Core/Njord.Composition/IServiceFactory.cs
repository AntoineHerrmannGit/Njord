using System.Diagnostics.CodeAnalysis;

namespace Njord.Composition;

/// <summary>
/// Gives the right service of a port for a key, among every service registered for that port. Injected in place of an
/// <see cref="IEnumerable{T}"/> of the services.
/// </summary>
/// <typeparam name="TKey">The type of the key.</typeparam>
/// <typeparam name="TService">The port.</typeparam>
public interface IServiceFactory<TKey, TService>
    where TKey : notnull
    where TService : IKeyedService<TKey>
{
    /// <summary>The keys served, one per service.</summary>
    IReadOnlyCollection<TKey> Keys { get; }

    /// <summary>Gives the service of <paramref name="key"/>; false when no service has this key.</summary>
    bool TryGet(TKey key, [MaybeNullWhen(false)] out TService service);
}
