using Microsoft.Extensions.Logging;
using Njord.Bus.Routing;

namespace Njord.Bus.Sockets;

/// <summary>
/// Connects the clients of a process to the router of the Host, through its Unix socket. The connections it makes
/// wait for a router not started yet, and reconnect on their own once lost (docs/04-protocole-bus.md §9.7).
/// </summary>
public sealed class SocketBusConnector : IBusConnector
{
    private readonly string _socketPath;
    private readonly BusCatalogSet _catalogs;
    private readonly SocketBusSettings _settings;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<SocketBusConnector> _logger;

    /// <summary>Prepares connections to the router listening on <paramref name="socketPath"/>.</summary>
    /// <param name="socketPath">Path of the socket of the router, see <see cref="BusSocketPath"/>.</param>
    /// <param name="catalogs">The contracts of the process, declared to the router at connection.</param>
    /// <param name="settings">Liveness, reconnection and bounds of the send queue.</param>
    /// <param name="timeProvider">Paces the heartbeats, the handshake timeout and the retries.</param>
    /// <param name="logger">Logs the waits for the router, its losses and the reconnections.</param>
    /// <exception cref="ArgumentException"><paramref name="socketPath"/> cannot address a Unix socket, or
    /// <paramref name="settings"/> holds inconsistent values.</exception>
    public SocketBusConnector(string socketPath, BusCatalogSet catalogs, SocketBusSettings settings, TimeProvider timeProvider, ILogger<SocketBusConnector> logger)
    {
        BusSocketPath.Validate(socketPath);
        ArgumentNullException.ThrowIfNull(catalogs);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(logger);
        settings.Validate();
        _socketPath = socketPath;
        _catalogs = catalogs;
        _settings = settings;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    /// <inheritdoc/>
    /// <remarks>Waits for a router not started yet, retrying until it answers or <paramref name="cancellationToken"/> is cancelled.</remarks>
    /// <exception cref="BusHandshakeException">The router refused the contracts of the process.</exception>
    /// <exception cref="OperationCanceledException">The caller gave up waiting for the router.</exception>
    public async ValueTask<IBusConnection> ConnectAsync(IFrameReceiver receiver, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(receiver);
        var connection = new ResilientSocketConnection(_socketPath, _catalogs, _settings, _timeProvider, receiver, _logger);
        try
        {
            await connection.StartAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            await connection.DisposeAsync().ConfigureAwait(false);
            throw;
        }

        return connection;
    }
}
