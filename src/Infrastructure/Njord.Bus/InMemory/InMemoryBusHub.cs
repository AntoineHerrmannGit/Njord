using Njord.Bus.Routing;
using Njord.Domain.Time;

namespace Njord.Bus.InMemory;

/// <summary>
/// A router inside one process: the clients connected to it exchange frames as they would through the router of the
/// Host, serialization included, but without socket. Used by tests, and inside a process.
/// </summary>
public sealed class InMemoryBusHub : IBusConnector
{
    private readonly BusRouter _router;

    /// <summary>Creates a router; <paramref name="clock"/> timestamps the replies it sends itself and the events it records.</summary>
    public InMemoryBusHub(IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        _router = new BusRouter(clock, BusReplayLimits.Default);
    }

    /// <summary>Connects in-process clients to an existing router, the one of a socket router.</summary>
    internal InMemoryBusHub(BusRouter router)
    {
        _router = router;
    }

    /// <inheritdoc/>
    public ValueTask<IBusConnection> ConnectAsync(IFrameReceiver receiver, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(receiver);
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult<IBusConnection>(new InMemoryConnection(_router, receiver));
    }
}
