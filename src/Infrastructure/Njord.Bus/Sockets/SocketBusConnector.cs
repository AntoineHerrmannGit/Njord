using System.Net.Sockets;
using Microsoft.Extensions.Logging;
using Njord.Bus.Routing;

namespace Njord.Bus.Sockets;

/// <summary>Connects the clients of a process to the router of the Host, through its Unix socket.</summary>
public sealed class SocketBusConnector : IBusConnector
{
    private readonly string _socketPath;
    private readonly ILogger<SocketBusConnector> _logger;

    /// <summary>Prepares connections to the router listening on <paramref name="socketPath"/>.</summary>
    /// <exception cref="ArgumentException"><paramref name="socketPath"/> cannot address a Unix socket.</exception>
    public SocketBusConnector(string socketPath, ILogger<SocketBusConnector> logger)
    {
        BusSocketPath.Validate(socketPath);
        ArgumentNullException.ThrowIfNull(logger);
        _socketPath = socketPath;
        _logger = logger;
    }

    /// <inheritdoc/>
    /// <exception cref="SocketException">No router listens on the socket.</exception>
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

        var connection = new SocketConnection(new SocketLink(socket), receiver, _socketPath, _logger);
        connection.Start();
        return connection;
    }
}
