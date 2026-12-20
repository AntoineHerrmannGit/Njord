using Njord.Bus.Topics;

namespace Njord.Bus;

/// <summary>
/// Events a subscription missed for good: neither received nor replayed. The service owning the data is then asked
/// for a snapshot. A bound is zero when unknown; <see cref="Topic"/> is <see cref="BusTopic.None"/> and
/// <see cref="Producer"/> empty when anything the subscription matches may be missing.
/// </summary>
/// <param name="Topic">The topic of the missing events.</param>
/// <param name="Producer">The client that published them.</param>
/// <param name="FirstMissing">The sequence number of the first missing event; zero when unknown.</param>
/// <param name="LastMissing">The sequence number of the last missing event; zero when unknown.</param>
public sealed record BusGap(BusTopic Topic, Guid Producer, long FirstMissing, long LastMissing)
{
    /// <summary>Anything the subscription matches may be missing: the router lost its history meanwhile.</summary>
    public static BusGap Anything { get; } = new(BusTopic.None, Guid.Empty, 0, 0);

    /// <summary>True when the gap concerns one producer on one topic, not the whole subscription.</summary>
    public bool IsOfOneSource
        => Topic.IsDefined;
}
