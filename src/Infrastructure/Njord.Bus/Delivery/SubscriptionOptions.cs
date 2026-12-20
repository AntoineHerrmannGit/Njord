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

    /// <summary>
    /// With <see cref="DeliveryMode.EveryMessage"/>, the most events waiting for the handler. Beyond, the events are
    /// set aside until the handler has caught up half of them, then reported as gaps in their place
    /// (docs/04-protocole-bus.md §9.8). A subscription with <see cref="DeliveryMode.LatestPerTopic"/> holds at most
    /// one event per topic and needs no bound.
    /// </summary>
    public int MaximumQueuedMessages { get; init; } = 10_000;

    /// <summary>Checks that the bound of the queue is positive.</summary>
    /// <exception cref="ArgumentException"><see cref="MaximumQueuedMessages"/> is zero or negative.</exception>
    public void Validate()
    {
        if (MaximumQueuedMessages <= 0)
        {
            throw new ArgumentException($"A subscription must be able to queue messages ({MaximumQueuedMessages}).");
        }
    }
}
