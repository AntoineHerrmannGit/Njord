using Njord.Bus.Frames;

namespace Njord.Bus.Routing;

/// <summary>The link from a client to the router: in memory, or over a socket to the router of the Host.</summary>
public interface IBusConnection : IAsyncDisposable
{
    /// <summary>Sends <paramref name="frame"/> to the router, which routes it to the matching subscriptions.</summary>
    ValueTask SendAsync(BusFrame frame, CancellationToken cancellationToken);

    /// <summary>Declares a subscription of the client to the router.</summary>
    void Subscribe(SubscriptionRoute route);

    /// <summary>Withdraws the subscription <paramref name="subscriptionId"/> of the client.</summary>
    void Unsubscribe(long subscriptionId);
}
