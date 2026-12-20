using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Njord.Bus.Sockets;

namespace Njord.Host;

/// <summary>
/// Runs the router of the bus for the lifetime of the Host: listens when the Host starts, disconnects every process
/// and removes the socket when it stops. A second Host on the same socket fails to start.
/// </summary>
internal sealed class BusRouterService : IHostedService
{
    private readonly SocketBusRouter _router;
    private readonly BusCatalogSet _catalogs;
    private readonly ILogger<BusRouterService> _logger;

    public BusRouterService(SocketBusRouter router, BusCatalogSet catalogs, ILogger<BusRouterService> logger)
    {
        _router = router;
        _catalogs = catalogs;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _router.StartAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            HostLog.RouterStartFailed(_logger, _router.SocketPath, exception);
            throw;
        }

        HostLog.Ready(_logger, _router.SocketPath, _catalogs);
    }

    public async Task StopAsync(CancellationToken cancellationToken)
        => await _router.DisposeAsync().ConfigureAwait(false);
}
