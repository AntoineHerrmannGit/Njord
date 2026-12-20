using Njord.Bus.Frames;

namespace Njord.Bus.Routing;

/// <summary>The link from a client to the router: in memory, or over a socket to the router of the Host.</summary>
public interface IBusConnection : IAsyncDisposable
{
    /// <summary>Raised when <see cref="State"/> changes: the router is lost, reached again, or refuses the process.</summary>
    event EventHandler<BusConnectionStateChangedEventArgs>? StateChanged;

    /// <summary>Where the connection stands.</summary>
    BusConnectionState State { get; }

    /// <summary>Sends <paramref name="frame"/> to the router, which routes it to the matching subscriptions.</summary>
    /// <exception cref="BusDisconnectedException">Not connected at the moment: nothing was sent.</exception>
    ValueTask SendAsync(BusFrame frame, CancellationToken cancellationToken);

    /// <summary>
    /// Declares a subscription of the client to the router, kept across reconnections. It takes effect once the router has processed it: messages
    /// this client sends afterwards are always routed after it; use <see cref="FlushAsync"/> to wait for it.
    /// </summary>
    void Subscribe(SubscriptionRoute route);

    /// <summary>Withdraws the subscription <paramref name="subscriptionId"/> of the client.</summary>
    void Unsubscribe(long subscriptionId);

    /// <summary>Completes once the router has processed everything this client sent before, subscriptions included.</summary>
    ValueTask FlushAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Asks the router again for the events a subscription missed. The router delivers those it still has to the
    /// subscription, as any frame, then answers with those gone for good; completes with them once every replayed
    /// event was delivered.
    /// </summary>
    /// <exception cref="BusDisconnectedException">Not connected, or lost before the answer.</exception>
    ValueTask<IReadOnlyList<BusGap>> ReplayAsync(ReplayRequest request, CancellationToken cancellationToken);
}
