namespace Njord.Bus.Routing;

/// <summary>A subscription in the routing table, with the client it belongs to.</summary>
/// <param name="Receiver">The client that receives the frames.</param>
/// <param name="Route">What the subscription receives.</param>
internal sealed record RouteEntry(IFrameReceiver Receiver, SubscriptionRoute Route);
