using System.Net.Sockets;
using Microsoft.Extensions.Logging;
using Njord.Bus.Routing;

namespace Njord.Bus.Sockets;

/// <summary>Connects the clients of a process to the router of the Host, through its Unix socket.</summary>
public sealed class SocketBusConnector : IBusConnector
{
    private readonly string _socketPath;
    private readonly BusCatalogSet _catalogs;
    private readonly BusLiveness _liveness;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<SocketBusConnector> _logger;

    /// <summary>Prepares connections to the router listening on <paramref name="socketPath"/>.</summary>
    /// <param name="socketPath">Path of the socket of the router, see <see cref="BusSocketPath"/>.</param>
    /// <param name="catalogs">The contracts of the process, declared to the router at connection.</param>
    /// <param name="liveness">Heartbeats and delays after which the router, or this process, is considered dead.</param>
    /// <param name="timeProvider">Paces the heartbeats and the handshake timeout.</param>
    /// <param name="logger">Logs the loss of the router.</param>
    /// <exception cref="ArgumentException"><paramref name="socketPath"/> cannot address a Unix socket, or the delays of
    /// <paramref name="liveness"/> are inconsistent.</exception>
    public SocketBusConnector(string socketPath, BusCatalogSet catalogs, BusLiveness liveness, TimeProvider timeProvider, ILogger<SocketBusConnector> logger)
    {
        BusSocketPath.Validate(socketPath);
        ArgumentNullException.ThrowIfNull(catalogs);
        ArgumentNullException.ThrowIfNull(liveness);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(logger);
        liveness.Validate();
        _socketPath = socketPath;
        _catalogs = catalogs;
        _liveness = liveness;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    /// <inheritdoc/>
    /// <exception cref="SocketException">No router listens on the socket.</exception>
    /// <exception cref="BusHandshakeException">The router refused the contracts of the process, or did not answer.</exception>
    public async ValueTask<IBusConnection> ConnectAsync(IFrameReceiver receiver, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(receiver);
        var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        try
        {
            await socket.ConnectAsync(new UnixDomainSocketEndPoint(_socketPath), cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            socket.Dispose();
            throw;
        }

        var connection = new SocketConnection(new SocketLink(socket, _timeProvider), receiver, _socketPath, _logger);
        connection.Start();
        try
        {
            await connection.GreetAsync(_catalogs, _liveness, _timeProvider, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            await connection.DisposeAsync().ConfigureAwait(false);
            throw;
        }

        return connection;
    }
}
