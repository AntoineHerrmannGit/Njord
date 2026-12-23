using Microsoft.Extensions.DependencyInjection;
using Njord.Strategies.Library;

namespace Njord.Strategies;

/// <summary>Registers the services of the strategies module.</summary>
public static class StrategiesServiceCollectionExtensions
{
    /// <summary>
    /// Registers the <see cref="StrategyLibrary"/>, over the <see cref="IStrategyFiles"/> and the compiler registered
    /// apart; nothing is read before it is asked.
    /// </summary>
    public static IServiceCollection AddStrategyLibrary(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddSingleton<StrategyLibrary>();
        return services;
    }
}
