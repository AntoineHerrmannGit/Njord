using Njord.Bus.Frames;
using Njord.Bus.Routing;

namespace Njord.Bus.InMemory;

/// <summary>The connection of one client to an <see cref="InMemoryBusHub"/>: frames are routed synchronously.</summary>
internal sealed class InMemoryConnection : IBusConnection
{
    private readonly InMemoryBusHub _hub;
    private readonly IFrameReceiver _receiver;
    private bool _isClosed;

    public InMemoryConnection(InMemoryBusHub hub, IFrameReceiver receiver)
    {
        _hub = hub;
        _receiver = receiver;
    }

    public ValueTask SendAsync(BusFrame frame, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ObjectDisposedException.ThrowIf(_isClosed, this);
        cancellationToken.ThrowIfCancellationRequested();
        _hub.Dispatch(frame);
        return ValueTask.CompletedTask;
    }

    public void Subscribe(SubscriptionRoute route)
    {
        ArgumentNullException.ThrowIfNull(route);
        ObjectDisposedException.ThrowIf(_isClosed, this);
        _hub.Subscribe(_receiver, route);
    }

    public void Unsubscribe(long subscriptionId)
        => _hub.Unsubscribe(_receiver, subscriptionId);

    public ValueTask DisposeAsync()
    {
        _isClosed = true;
        _hub.Disconnect(_receiver);
        return ValueTask.CompletedTask;
    }
}
