using System.Collections.Concurrent;
using System.Net.Sockets;
using Microsoft.Extensions.Logging;
using Njord.Bus.InMemory;
using Njord.Bus.Routing;
using Njord.Domain.Time;

namespace Njord.Bus.Sockets;

/// <summary>
/// The router of the bus for the processes of the machine: listens on a Unix socket, the same on Windows and Linux,
/// and routes the frames of every connected client. Hosted by the Host process.
/// </summary>
public sealed class SocketBusRouter : IAsyncDisposable
{
    private readonly BusRouter _router;
    private readonly BusCatalogSet _catalogs;
    private readonly SocketBusSettings _settings;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<SocketBusRouter> _logger;
    private readonly ConcurrentDictionary<RouterSession, byte> _sessions = new();
    private readonly CancellationTokenSource _stopping = new();
    private readonly Lazy<Task> _disposal;
    private Socket? _listener;
    private Task _accepting = Task.CompletedTask;
    private long _lastClientNumber;

    /// <summary>Prepares a router listening on <paramref name="socketPath"/>.</summary>
    /// <param name="socketPath">Path of the socket, see <see cref="BusSocketPath"/>.</param>
    /// <param name="catalogs">The contracts of the installation: a process declaring other ones is refused.</param>
    /// <param name="settings">Liveness, bounds of the send queue of each client and of the replay buffer; the
    /// reconnection is unused.</param>
    /// <param name="clock">Timestamps the replies the router sends itself and the events it records for replay.</param>
    /// <param name="timeProvider">Paces the heartbeats and the handshake timeout.</param>
    /// <param name="logger">Logs the clients connected and the failures.</param>
    /// <exception cref="ArgumentException"><paramref name="socketPath"/> cannot address a Unix socket, or
    /// <paramref name="settings"/> holds inconsistent values.</exception>
    public SocketBusRouter(
        string socketPath, BusCatalogSet catalogs, SocketBusSettings settings, IClock clock, TimeProvider timeProvider, ILogger<SocketBusRouter> logger)
    {
        BusSocketPath.Validate(socketPath);
        ArgumentNullException.ThrowIfNull(catalogs);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(logger);
        settings.Validate();
        SocketPath = socketPath;
        _catalogs = catalogs;
        _settings = settings;
        _timeProvider = timeProvider;
        _router = new BusRouter(clock, settings.Replay);
        LocalConnector = new InMemoryBusHub(_router);
        _logger = logger;
        _disposal = new Lazy<Task>(DisposeOnceAsync);
    }

    /// <summary>The path the router listens on.</summary>
    public string SocketPath { get; }

    /// <summary>
    /// Connects the clients of the process that hosts the router: same routing and serialization as through the
    /// socket, without the round trip through it, nor handshake since they are built with the router.
    /// </summary>
    public IBusConnector LocalConnector { get; }

    /// <summary>
    /// Starts listening. Removes the socket file left by a router that stopped abruptly, but never takes the place of
    /// a router still running.
    /// </summary>
    /// <exception cref="InvalidOperationException">Another router already listens on <see cref="SocketPath"/>.</exception>
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(SocketPath)!);
        await RemoveStaleSocketAsync(cancellationToken).ConfigureAwait(false);
        var listener = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        try
        {
            listener.Bind(new UnixDomainSocketEndPoint(SocketPath));
            listener.Listen();
        }
        catch
        {
            listener.Dispose();
            throw;
        }

        _listener = listener;
        _accepting = Task.Run(AcceptAsync, CancellationToken.None);
        SocketBusLog.RouterStarted(_logger, SocketPath);
    }

    /// <summary>Stops listening, disconnects every client and removes the socket file. May be called several times.</summary>
    public ValueTask DisposeAsync()
        => new(_disposal.Value);

    private async Task DisposeOnceAsync()
    {
        await _stopping.CancelAsync().ConfigureAwait(false);
        _listener?.Dispose();
        await _accepting.ConfigureAwait(false);
        foreach (var session in _sessions.Keys)
        {
            await session.DisposeAsync().ConfigureAwait(false);
        }

        if (_listener != null)
        {
            File.Delete(SocketPath);
        }

        _stopping.Dispose();
    }

    private async Task AcceptAsync()
    {
        try
        {
            while (true)
            {
                var socket = await _listener!.AcceptAsync(_stopping.Token).ConfigureAwait(false);
                var number = Interlocked.Increment(ref _lastClientNumber);
                var session = new RouterSession(
                    number, new SocketLink(socket, _timeProvider, _settings.QueueLimits), _router, _catalogs, _settings.Liveness, _timeProvider, Release, _logger);
                _sessions[session] = 0;
                SocketBusLog.ClientConnected(_logger, number);
                session.Start();
            }
        }
        catch (Exception) when (_stopping.IsCancellationRequested)
        {
            // Stopping: the pending accept was cancelled, or the listener closed under it.
        }
        catch (SocketException exception)
        {
            SocketBusLog.AcceptFailed(_logger, SocketPath, exception);
        }
    }

    /// <summary>Releases the socket of a client that left; the session stays known until released, for DisposeAsync.</summary>
    private void Release(RouterSession session)
        => _ = Task.Run(async () =>
        {
            await session.DisposeAsync().ConfigureAwait(false);
            _sessions.TryRemove(session, out _);
        });

    private async Task RemoveStaleSocketAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(SocketPath))
        {
            return;
        }

        using var probe = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        try
        {
            await probe.ConnectAsync(new UnixDomainSocketEndPoint(SocketPath), cancellationToken).ConfigureAwait(false);
        }
        catch (SocketException)
        {
            File.Delete(SocketPath);
            SocketBusLog.StaleSocketRemoved(_logger, SocketPath);
            return;
        }

        throw new InvalidOperationException($"A bus router already listens on '{SocketPath}'.");
    }
}
