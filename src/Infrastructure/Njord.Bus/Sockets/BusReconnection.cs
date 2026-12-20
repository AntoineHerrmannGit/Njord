namespace Njord.Bus.Sockets;

/// <summary>
/// How a process retries to reach the router of the bus, at start or once the connection is lost
/// (docs/04-protocole-bus.md §9.7): a first attempt at once, then waits that double from <see cref="InitialDelay"/> up
/// to <see cref="MaximumDelay"/>, without end. Each wait varies by up to <see cref="JitterRatio"/>, so that the
/// processes of the desk do not all knock at once when the Host restarts.
/// </summary>
public sealed record BusReconnection
{
    /// <summary>The settings of an installation that changed none: 100 ms, doubled, 5 s at most, 20 % of jitter.</summary>
    public static BusReconnection Default { get; } = new();

    /// <summary>Wait after the first failed attempt.</summary>
    public TimeSpan InitialDelay { get; init; } = TimeSpan.FromMilliseconds(100);

    /// <summary>Longest wait between two attempts.</summary>
    public TimeSpan MaximumDelay { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>Share by which each wait may be shorter or longer, between 0 and 1.</summary>
    public double JitterRatio { get; init; } = 0.2;

    /// <summary>The wait after the failed attempt number <paramref name="failedAttempts"/>.</summary>
    /// <param name="failedAttempts">Attempts failed so far, one or more.</param>
    /// <param name="random">A random number between 0 and 1, which places the wait within the jitter.</param>
    public TimeSpan DelayAfter(int failedAttempts, double random)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(failedAttempts, 1);
        var delay = InitialDelay;
        for (var attempt = 1; attempt < failedAttempts && delay < MaximumDelay; attempt++)
        {
            delay *= 2;
        }

        if (delay > MaximumDelay)
        {
            delay = MaximumDelay;
        }

        var jitter = 1 + (JitterRatio * ((2 * random) - 1));
        return delay * jitter;
    }

    /// <summary>Checks that the delays are consistent with one another.</summary>
    /// <exception cref="ArgumentException">A delay is not positive, the maximum is below the first wait, or the
    /// jitter is outside 0 to 1.</exception>
    public void Validate()
    {
        if (InitialDelay <= TimeSpan.Zero || MaximumDelay < InitialDelay)
        {
            throw new ArgumentException($"The first wait ({InitialDelay}) must be positive and at most the longest one ({MaximumDelay}).");
        }

        if (JitterRatio < 0 || JitterRatio > 1)
        {
            throw new ArgumentException($"The jitter ratio ({JitterRatio}) must be between 0 and 1.");
        }
    }
}
