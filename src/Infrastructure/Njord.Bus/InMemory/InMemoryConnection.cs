using Njord.Bus.Frames;
using Njord.Bus.Routing;

namespace Njord.Bus.InMemory;

/// <summary>The connection of one client to an <see cref="InMemoryBusHub"/>: frames are routed synchronously.</summary>
internal sealed class InMemoryConnection : IBusConnection
{
    private readonly BusRouter _router;
    private readonly IFrameReceiver _receiver;
    private bool _isClosed;

    public InMemoryConnection(BusRouter router, IFrameReceiver receiver)
    {
        _router = router;
        _receiver = receiver;
    }

    /// <summary>Never raised: a connection in memory is never lost.</summary>
    public event EventHandler<BusConnectionStateChangedEventArgs>? StateChanged
    {
        add
        {
        }

        remove
        {
        }
    }

    public BusConnectionState State
        => _isClosed ? BusConnectionState.Closed : BusConnectionState.Connected;

    public ValueTask SendAsync(BusFrame frame, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ObjectDisposedException.ThrowIf(_isClosed, this);
        cancellationToken.ThrowIfCancellationRequested();
        _router.Dispatch(frame);
        return ValueTask.CompletedTask;
    }

    public void Subscribe(SubscriptionRoute route)
    {
        ArgumentNullException.ThrowIfNull(route);
        ObjectDisposedException.ThrowIf(_isClosed, this);
        _router.Subscribe(_receiver, route);
    }

    public void Unsubscribe(long subscriptionId)
        => _router.Unsubscribe(_receiver, subscriptionId);

    /// <summary>Completes at once: routing in memory is synchronous.</summary>
    public ValueTask FlushAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.CompletedTask;
    }

    public ValueTask DisposeAsync()
    {
        _isClosed = true;
        _router.Disconnect(_receiver);
        return ValueTask.CompletedTask;
    }
}
