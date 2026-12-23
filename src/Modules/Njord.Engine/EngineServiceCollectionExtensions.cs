using Microsoft.Extensions.DependencyInjection;
using Njord.Composition;
using Njord.Engine.Agents;
using Njord.Engine.Trading;

namespace Njord.Engine;

/// <summary>Registers the services of the engine module.</summary>
public static class EngineServiceCollectionExtensions
{
    /// <summary>
    /// Registers the agents shipped with Njord, and the <see cref="IServiceFactory{TKey, TService}"/> that finds the
    /// <see cref="ITradingAgentFactory"/> of a name among every one registered.
    /// </summary>
    public static IServiceCollection AddTradingAgents(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddSingleton<ITradingAgentFactory, BuyAndHoldAgentFactory>();
        services.AddKeyedServiceFactory<string, ITradingAgentFactory>();
        return services;
    }
}
