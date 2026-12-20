using Njord.Domain.Time;

namespace Njord.Bus.Routing;

/// <summary>
/// A client asks the router for the events of one of its subscriptions it did not receive: those of its replay buffer
/// that match the subscription, recorded since <paramref name="Since"/>, and numbered after the position given for
/// their producer and topic.
/// </summary>
/// <param name="SubscriptionId">The subscription, already declared to the router.</param>
/// <param name="Since">When the subscription began: nothing recorded before is for it.</param>
/// <param name="OnlyListed">True to ask only for the producers and topics of <paramref name="Known"/>; false to ask also
/// for those the subscription never received anything from.</param>
/// <param name="Known">Where the subscription stands on each producer and topic it received events from.</param>
public sealed record ReplayRequest(long SubscriptionId, Timestamp Since, bool OnlyListed, IReadOnlyList<ReplayPosition> Known);
