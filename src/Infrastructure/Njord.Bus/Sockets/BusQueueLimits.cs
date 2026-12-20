namespace Njord.Bus.Sockets;

/// <summary>
/// Bounds of the send queue of each end of a bus socket (docs/04-protocole-bus.md §9.8): the queue is full as soon as
/// either bound is reached. A message larger than the bound still leaves when it is alone in the queue.
/// </summary>
public sealed record BusQueueLimits
{
    /// <summary>The bounds of an installation that changed none: 64 MiB and 100 000 messages.</summary>
    public static BusQueueLimits Default { get; } = new();

    /// <summary>Most bytes waiting to be written to the socket.</summary>
    public long MaximumBytes { get; init; } = 64L * 1024 * 1024;

    /// <summary>Most messages waiting to be written to the socket.</summary>
    public int MaximumMessages { get; init; } = 100_000;

    /// <summary>Checks that both bounds are positive.</summary>
    /// <exception cref="ArgumentException">A bound is zero or negative.</exception>
    public void Validate()
    {
        if (MaximumBytes <= 0 || MaximumMessages <= 0)
        {
            throw new ArgumentException($"The bounds of a send queue ({MaximumBytes} bytes, {MaximumMessages} messages) must be positive.");
        }
    }
}
