namespace Njord.Bus.Protocol;

/// <summary>
/// How long a client remembers the commands its handlers already acknowledged (docs/04-protocole-bus.md §9.10), so that
/// a command sent again after a reconnection gets the same acknowledgement without being handled twice. The oldest
/// command is forgotten first, as soon as either bound is exceeded.
/// </summary>
public sealed record CommandDeduplicationLimits
{
    /// <summary>The bounds of an installation that changed none: 10 minutes and 100 000 commands.</summary>
    public static CommandDeduplicationLimits Default { get; } = new();

    /// <summary>Oldest command remembered.</summary>
    public TimeSpan MaximumAge { get; init; } = TimeSpan.FromMinutes(10);

    /// <summary>Most commands remembered.</summary>
    public int MaximumCommands { get; init; } = 100_000;

    /// <summary>Checks that both bounds are positive.</summary>
    /// <exception cref="ArgumentException">A bound is zero or negative.</exception>
    public void Validate()
    {
        if (MaximumAge <= TimeSpan.Zero || MaximumCommands <= 0)
        {
            throw new ArgumentException($"The memory of the commands handled ({MaximumAge}, {MaximumCommands} commands) must be positive.");
        }
    }
}
