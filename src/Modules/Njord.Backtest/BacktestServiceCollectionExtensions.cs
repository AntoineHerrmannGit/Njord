using Microsoft.Extensions.DependencyInjection;
using Njord.Backtest.Preparation;
using Njord.Backtest.Replay;
using Njord.Backtest.Requests;

namespace Njord.Backtest;

/// <summary>Registers the services of the backtest module.</summary>
public static class BacktestServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="BacktestPreparation"/> and <see cref="BacktestRunner"/>. The process also registers the market
    /// data history, the instrument reference with the market rules, the stores of the corporate actions and of the
    /// results, the agents and a clock.
    /// </summary>
    /// <param name="services">The services of the process.</param>
    public static IServiceCollection AddBacktest(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddSingleton<ReplayPreparation>();
        services.AddSingleton<BacktestPreparation>();
        services.AddSingleton<BacktestPlanner>();
        services.AddSingleton<BacktestRunner>();
        return services;
    }
}
