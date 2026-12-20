using System.Net.Sockets;
using Microsoft.Extensions.Logging;
using Njord.Bus.Frames;
using Njord.Bus.Routing;

namespace Njord.Bus.Sockets;

/// <summary>
/// The connection of a client to the router of the Host, which survives the loss of its socket. It keeps the
/// subscriptions of the client; when the socket is lost, it opens another one, as often as needed, says hello again
/// and declares the subscriptions again, unseen by the client. Meanwhile sending fails at once with a
/// <see cref="BusDisconnectedException"/>. A refusal at reconnection ends the retries for good.
/// </summary>
internal sealed class ResilientSocketConnection : IBusConnection
{
    private readonly string _socketPath;
    private readonly BusCatalogSet _catalogs;
    private readonly SocketBusSettings _settings;
    private readonly TimeProvider _timeProvider;
    private readonly IFrameReceiver _receiver;
    private readonly ILogger _logger;
    private readonly Lock _gate = new();
    private readonly Dictionary<long, SubscriptionRoute> _routes = [];
    private readonly CancellationTokenSource _stopping = new();
    private SocketConnection? _current;
    private BusConnectionState _state = BusConnectionState.Reconnecting;
    private string? _refusal;
    private Task _reconnecting = Task.CompletedTask;
    private int _isDisposed;

    public ResilientSocketConnection(
        string socketPath, BusCatalogSet catalogs, SocketBusSettings settings, TimeProvider timeProvider, IFrameReceiver receiver, ILogger logger)
    {
        _socketPath = socketPath;
        _catalogs = catalogs;
        _settings = settings;
        _timeProvider = timeProvider;
        _receiver = receiver;
        _logger = logger;
    }

    public event EventHandler<BusConnectionStateChangedEventArgs>? StateChanged;

    public BusConnectionState State
    {
        get
        {
            lock (_gate)
            {
                return _state;
            }
        }
    }

    #region Connection

    /// <summary>Connects for the first time, waiting for a router not started yet until it answers or the caller cancels.</summary>
    /// <exception cref="BusHandshakeException">The router refused the contracts of the process.</exception>
    /// <exception cref="OperationCanceledException">The caller gave up waiting.</exception>
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        using var stopping = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _stopping.Token);
        var (connection, _) = await OpenWithRetriesAsync(isFirstConnection: true, stopping.Token).ConfigureAwait(false);
        Adopt(connection);
    }

    /// <summary>Opens a socket connection, retrying with growing waits until it succeeds, is refused or cancelled.</summary>
    private async Task<(SocketConnection Connection, int Attempts)> OpenWithRetriesAsync(bool isFirstConnection, CancellationToken cancellationToken)
    {
        var failedAttempts = 0;
        while (true)
        {
            try
            {
                var connection = await SocketConnection.OpenAsync(
                    _socketPath, _catalogs, _settings, _timeProvider, _receiver, OnLost, cancellationToken).ConfigureAwait(false);
                return (connection, failedAttempts + 1);
            }
            catch (Exception exception) when (exception is SocketException || exception is TimeoutException || exception is BusDisconnectedException)
            {
                // No router yet, a router starting or stopping: worth another attempt, unlike a refusal.
                failedAttempts++;
                if (isFirstConnection && failedAttempts == 1)
                {
                    SocketBusLog.WaitingForRouter(_logger, _socketPath, exception);
                }
            }

            var delay = _settings.Reconnection.DelayAfter(failedAttempts, Random.Shared.NextDouble());
            await Task.Delay(delay, _timeProvider, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Makes <paramref name="connection"/> the current one and declares the subscriptions on it.</summary>
    private void Adopt(SocketConnection connection)
    {
        lock (_gate)
        {
            if (_stopping.IsCancellationRequested)
            {
                _ = connection.DisposeAsync().AsTask();
                return;
            }

            _current = connection;
            _state = BusConnectionState.Connected;
            try
            {
                foreach (var route in _routes.Values)
                {
                    connection.Subscribe(route);
                }
            }
            catch (BusDisconnectedException)
            {
                // Lost again already: handled below, as any loss.
            }
        }

        if (connection.IsClosed)
        {
            // Lost before it became current: its report was ignored, so the loss is handled here.
            OnLost(connection, null);
        }
    }

    #endregion

    #region Reconnection

    /// <summary>The current socket connection is lost: retries in the background.</summary>
    private void OnLost(SocketConnection lost, Exception? failure)
    {
        lock (_gate)
        {
            if (_current != lost)
            {
                return;
            }

            _current = null;
            _state = BusConnectionState.Reconnecting;
            _reconnecting = Task.Run(ReconnectAsync);
        }

        _ = lost.DisposeAsync().AsTask();
        SocketBusLog.RouterLost(_logger, _socketPath, failure);
        Raise(BusConnectionState.Reconnecting, failure?.Message ?? "The router closed the connection.");
    }

    private async Task ReconnectAsync()
    {
        var lostAt = _timeProvider.GetTimestamp();
        try
        {
            var (connection, attempts) = await OpenWithRetriesAsync(isFirstConnection: false, _stopping.Token).ConfigureAwait(false);
            Adopt(connection);
            if (connection.IsClosed || _stopping.IsCancellationRequested)
            {
                return;
            }

            var outage = _timeProvider.GetElapsedTime(lostAt);
            SocketBusLog.Reconnected(_logger, _socketPath, outage, attempts);
            Raise(BusConnectionState.Connected, null);
        }
        catch (BusHandshakeException exception)
        {
            lock (_gate)
            {
                _state = BusConnectionState.Refused;
                _refusal = exception.Message;
            }

            SocketBusLog.ReconnectionRefused(_logger, _socketPath, exception.Message);
            Raise(BusConnectionState.Refused, exception.Message);
        }
        catch (OperationCanceledException) when (_stopping.IsCancellationRequested)
        {
            // Closing.
        }
    }

    #endregion

    #region Sending

    /// <exception cref="BusDisconnectedException">Not connected at the moment: nothing was sent.</exception>
    public ValueTask SendAsync(BusFrame frame, CancellationToken cancellationToken)
        => CurrentOrThrow().SendAsync(frame, cancellationToken);

    /// <summary>Keeps the subscription, declared now if connected, and again at every reconnection.</summary>
    public void Subscribe(SubscriptionRoute route)
    {
        ArgumentNullException.ThrowIfNull(route);
        lock (_gate)
        {
            _routes[route.Id] = route;
            try
            {
                _current?.Subscribe(route);
            }
            catch (BusDisconnectedException)
            {
                // Lost meanwhile: declared at the reconnection.
            }
        }
    }

    public void Unsubscribe(long subscriptionId)
    {
        lock (_gate)
        {
            _routes.Remove(subscriptionId);
            _current?.Unsubscribe(subscriptionId);
        }
    }

    /// <exception cref="BusDisconnectedException">Not connected at the moment, or lost before the router answered.</exception>
    public ValueTask FlushAsync(CancellationToken cancellationToken)
        => CurrentOrThrow().FlushAsync(cancellationToken);

    public ValueTask<IReadOnlyList<BusGap>> ReplayAsync(ReplayRequest request, CancellationToken cancellationToken)
        => CurrentOrThrow().ReplayAsync(request, cancellationToken);

    private SocketConnection CurrentOrThrow()
    {
        var current = Volatile.Read(ref _current);
        if (current != null)
        {
            return current;
        }

        lock (_gate)
        {
            var reason = _state switch
            {
                BusConnectionState.Refused => $"The bus router on '{_socketPath}' refused this process: {_refusal}",
                BusConnectionState.Closed => $"The connection to the bus router on '{_socketPath}' is closed.",
                _ => $"The connection to the bus router on '{_socketPath}' is lost: reconnecting.",
            };
            throw new BusDisconnectedException(reason);
        }
    }

    #endregion

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _isDisposed, 1) == 1)
        {
            return;
        }

        SocketConnection? current;
        Task reconnecting;
        await _stopping.CancelAsync().ConfigureAwait(false);
        lock (_gate)
        {
            current = _current;
            _current = null;
            _state = BusConnectionState.Closed;
            reconnecting = _reconnecting;
        }

        await reconnecting.ConfigureAwait(false);
        if (current != null)
        {
            await current.DisposeAsync().ConfigureAwait(false);
        }

        _stopping.Dispose();
        Raise(BusConnectionState.Closed, null);
    }

    private void Raise(BusConnectionState state, string? reason)
        => StateChanged?.Invoke(this, new BusConnectionStateChangedEventArgs(state, reason));
}
