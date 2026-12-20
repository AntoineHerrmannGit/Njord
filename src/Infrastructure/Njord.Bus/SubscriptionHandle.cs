namespace Njord.Bus;

/// <summary>Returned by a subscription method: disposing it withdraws the subscription from the client and the router.</summary>
internal sealed class SubscriptionHandle : IAsyncDisposable
{
    private readonly BusClient _client;
    private readonly long _subscriptionId;

    public SubscriptionHandle(BusClient client, long subscriptionId)
    {
        _client = client;
        _subscriptionId = subscriptionId;
    }

    public ValueTask DisposeAsync()
        => new(_client.UnsubscribeAsync(_subscriptionId));
}
