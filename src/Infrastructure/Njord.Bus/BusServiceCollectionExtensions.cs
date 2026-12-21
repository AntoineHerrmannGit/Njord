using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Njord.Bus.Routing;
using Njord.Bus.Sockets;
using Njord.Domain.Time;

namespace Njord.Bus;

/// <summary>Registers the bus of the process.</summary>
public static class BusServiceCollectionExtensions
{
    /// <summary>
    /// Registers the router of the bus (docs/04-protocole-bus.md), configured from <paramref name="section"/> and open
    /// to the processes that declare exactly <paramref name="catalogs"/>, with an <see cref="IBusClientFactory"/> that
    /// connects the clients of this process to it in memory. The process also registers a clock, a
    /// <see cref="TimeProvider"/> and the logging, and starts and stops the router.
    /// </summary>
    /// <param name="services">The services of the process.</param>
    /// <param name="section">The section <c>Njord:Bus</c> of the configuration.</param>
    /// <param name="catalogs">The contracts of the installation.</param>
    public static IServiceCollection AddSocketBusRouter(this IServiceCollection services, IConfiguration section, BusCatalogSet catalogs)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(section);
        ArgumentNullException.ThrowIfNull(catalogs);
        services.Configure<BusOptions>(section);
        services.AddSingleton(catalogs);
        services.AddSingleton(provider => CreateRouter(provider.GetRequiredService<IOptions<BusOptions>>().Value, provider));
        services.AddSingleton<IBusConnector>(provider => provider.GetRequiredService<SocketBusRouter>().LocalConnector);
        services.AddSingleton<IBusClientFactory, BusClientFactory>();
        return services;
    }

    private static SocketBusRouter CreateRouter(BusOptions options, IServiceProvider provider)
        => new(
            options.SocketPathOrDefault(),
            provider.GetRequiredService<BusCatalogSet>(),
            options.ToSettings(),
            provider.GetRequiredService<IClock>(),
            provider.GetRequiredService<TimeProvider>(),
            provider.GetRequiredService<ILogger<SocketBusRouter>>());
}
