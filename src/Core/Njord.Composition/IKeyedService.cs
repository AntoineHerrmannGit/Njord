namespace Njord.Composition;

/// <summary>
/// A service among several implementing the same port, told apart by its key, such as the source of a historical data
/// provider. Its consumers reach it through an <see cref="IServiceFactory{TKey, TService}"/>, never as a list.
/// </summary>
/// <typeparam name="TKey">The type of the key.</typeparam>
public interface IKeyedService<out TKey>
    where TKey : notnull
{
    /// <summary>The key of this service, unique among the services of its port.</summary>
    TKey Key { get; }
}
