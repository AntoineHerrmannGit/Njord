namespace Njord.Bus.Routing;

/// <summary>
/// Bounds of the replay buffer of the router (docs/04-protocole-bus.md §9.9): the events it keeps in memory so that a
/// client can ask again for those it missed. The oldest event leaves first as soon as any bound is exceeded.
/// </summary>
public sealed record BusReplayLimits
{
    /// <summary>The bounds of an installation that changed none: 1 000 events per topic, 256 MiB and 5 minutes in all.</summary>
    public static BusReplayLimits Default { get; } = new();

    /// <summary>Most events kept for one topic, whatever their producers.</summary>
    public int MaximumEventsPerTopic { get; init; } = 1_000;

    /// <summary>Most bytes kept in all.</summary>
    public long MaximumBytes { get; init; } = 256L * 1024 * 1024;

    /// <summary>Oldest event kept.</summary>
    public TimeSpan MaximumAge { get; init; } = TimeSpan.FromMinutes(5);

    /// <summary>Checks that every bound is positive.</summary>
    /// <exception cref="ArgumentException">A bound is zero or negative.</exception>
    public void Validate()
    {
        if (MaximumEventsPerTopic <= 0 || MaximumBytes <= 0 || MaximumAge <= TimeSpan.Zero)
        {
            throw new ArgumentException(
                $"The bounds of the replay buffer ({MaximumEventsPerTopic} events per topic, {MaximumBytes} bytes, {MaximumAge}) must be positive.");
        }
    }
}
