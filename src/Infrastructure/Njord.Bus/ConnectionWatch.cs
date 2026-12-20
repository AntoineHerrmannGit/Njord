namespace Njord.Bus;

/// <summary>
/// Follows the state of the connection of a client for the commands and requests waiting for their reply: lets them
/// wait until the client is connected, and learn when the connection they were sent on is lost, to send them again.
/// </summary>
internal sealed class ConnectionWatch
{
    private readonly Lock _gate = new();
    private TaskCompletionSource _connected = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private TaskCompletionSource _lost = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public ConnectionWatch(BusConnectionState initialState)
    {
        OnStateChanged(initialState, null);
    }

    /// <summary>
    /// Completes once connected, at once if connected now; fails with <see cref="BusDisconnectedException"/> once
    /// the connection is refused or closed for good.
    /// </summary>
    public Task Connected
    {
        get
        {
            lock (_gate)
            {
                return _connected.Task;
            }
        }
    }

    /// <summary>Completes once the current connection is lost; already complete while not connected.</summary>
    public Task Lost
    {
        get
        {
            lock (_gate)
            {
                return _lost.Task;
            }
        }
    }

    public void OnStateChanged(BusConnectionState state, string? reason)
    {
        lock (_gate)
        {
            switch (state)
            {
                case BusConnectionState.Connected:
                    _connected.TrySetResult();
                    if (_lost.Task.IsCompleted)
                    {
                        _lost = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                    }

                    break;
                case BusConnectionState.Reconnecting:
                    _lost.TrySetResult();
                    if (_connected.Task.IsCompleted)
                    {
                        _connected = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                    }

                    break;
                default:
                    _lost.TrySetResult();
                    if (_connected.Task.IsCompleted)
                    {
                        _connected = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                    }

                    _connected.TrySetException(new BusDisconnectedException(reason ?? $"The connection to the bus router is {state.ToString().ToLowerInvariant()}."));
                    break;
            }
        }
    }
}
