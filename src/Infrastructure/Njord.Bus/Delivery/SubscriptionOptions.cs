namespace Njord.Bus.Delivery;

/// <summary>How a subscription to events receives them.</summary>
public sealed record SubscriptionOptions
{
    /// <summary>What the subscription keeps when its handler is slow.</summary>
    public DeliveryMode Mode { get; init; } = DeliveryMode.EveryMessage;

    /// <summary>What it does with the events it missed.</summary>
    public CatchUpStrategy CatchUp { get; init; } = CatchUpStrategy.Replay;

    /// <summary>
    /// Called with each gap, in the flow of the subscription, after the events received before it and before those
    /// received after: the service asks there for a snapshot. Null to only log it and raise
    /// <see cref="IMessageBus.GapDetected"/>.
    /// </summary>
    public BusGapHandler? OnGap { get; init; }
}
