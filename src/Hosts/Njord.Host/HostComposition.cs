using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Njord.Bus.Routing;
using Njord.Bus.Sockets;
using Njord.Domain.Time;
using Njord.Platform.Time;

namespace Njord.Host;

/// <summary>Composes the Host process: configuration, clock, contracts, the router of the bus and the market data history.</summary>
public static class HostComposition
{
    /// <summary>The contracts of the installation: every process must declare exactly these to join the bus.</summary>
    public static BusCatalogSet Catalogs { get; } = new([Njord.Contracts.BusContractCatalog.Identity]);

    /// <summary>Creates the builder of the Host, configured from <paramref name="args"/>, appsettings.json and the environment.</summary>
    public static HostApplicationBuilder CreateBuilder(string[] args)
    {
        var builder = Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder(args);
        builder.Services.Configure<BusOptions>(builder.Configuration.GetSection(BusOptions.Section));
        builder.Services.AddSingleton<IClock, SystemClock>();
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton(Catalogs);
        builder.Services.AddSingleton(services =>
        {
            var options = services.GetRequiredService<IOptions<BusOptions>>().Value;
            return new SocketBusRouter(
                SocketPathOf(options),
                services.GetRequiredService<BusCatalogSet>(),
                options.ToSettings(),
                services.GetRequiredService<IClock>(),
                services.GetRequiredService<TimeProvider>(),
                services.GetRequiredService<ILogger<SocketBusRouter>>());
        });
        builder.Services.AddSingleton<IBusConnector>(services => services.GetRequiredService<SocketBusRouter>().LocalConnector);
        builder.Services.AddHostedService<BusRouterService>();
        HistoryComposition.AddMarketDataHistory(builder);
        return builder;
    }

    private static string SocketPathOf(BusOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.SocketPath))
        {
            return BusSocketPath.Default;
        }

        return options.SocketPath;
    }
}
