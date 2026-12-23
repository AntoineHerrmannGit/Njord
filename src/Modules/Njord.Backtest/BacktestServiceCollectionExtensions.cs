using Microsoft.Extensions.DependencyInjection;
using Njord.Backtest.Preparation;
using Njord.Backtest.Replay;

namespace Njord.Backtest;

/// <summary>Registers the services of the backtest module.</summary>
public static class BacktestServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="BacktestPreparation"/>. The process also registers the market data history and the store of
    /// the corporate actions.
    /// </summary>
    /// <param name="services">The services of the process.</param>
    public static IServiceCollection AddBacktest(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddSingleton<ReplayPreparation>();
        services.AddSingleton<BacktestPreparation>();
        return services;
    }
}
