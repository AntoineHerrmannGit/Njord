namespace Njord.Bus.Sockets;

/// <summary>
/// How both ends of a bus socket tell that the other one is alive (docs/04-protocole-bus.md §9.6). An end with
/// nothing to send during <see cref="HeartbeatInterval"/> sends a heartbeat, so a busy connection pays nothing; an end
/// that receives nothing for as long as the other one announced at the handshake declares it dead and closes.
/// </summary>
public sealed record BusLiveness
{
    /// <summary>Largest delay the handshake can announce: milliseconds on four bytes.</summary>
    private static readonly TimeSpan _largestAnnounced = TimeSpan.FromMilliseconds(uint.MaxValue);

    /// <summary>The settings of an installation that changed none: heartbeat after 5 s of silence, dead after 1 min.</summary>
    public static BusLiveness Default { get; } = new();

    /// <summary>Silence after which an end sends a heartbeat. Also the period at which it checks the other end.</summary>
    public TimeSpan HeartbeatInterval { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>Silence after which this process asks to be considered dead, announced to the other end.</summary>
    public TimeSpan DeadAfter { get; init; } = TimeSpan.FromMinutes(1);

    /// <summary>
    /// Replaces <see cref="DeadAfter"/> when a debugger is attached at connection: a process stopped on a breakpoint
    /// sends no heartbeat, and must not be cut while it is being debugged.
    /// </summary>
    public TimeSpan DeadAfterUnderDebugger { get; init; } = TimeSpan.FromMinutes(30);

    /// <summary>Longest wait for the handshake: the welcome of the router, or the hello of a new client.</summary>
    public TimeSpan HandshakeTimeout { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>The silence this process announces at the handshake.</summary>
    public TimeSpan DeadAfterFor(bool isDebuggerAttached)
    {
        if (isDebuggerAttached)
        {
            return DeadAfterUnderDebugger;
        }

        return DeadAfter;
    }

    /// <summary>Checks that the delays are consistent with one another.</summary>
    /// <exception cref="ArgumentException">A delay is not positive, too large to announce, or a connection would be
    /// declared dead before two heartbeats could arrive.</exception>
    public void Validate()
    {
        if (HeartbeatInterval <= TimeSpan.Zero || HandshakeTimeout <= TimeSpan.Zero)
        {
            throw new ArgumentException($"The heartbeat interval ({HeartbeatInterval}) and the handshake timeout ({HandshakeTimeout}) must be positive.");
        }

        if (DeadAfter < 2 * HeartbeatInterval)
        {
            throw new ArgumentException($"A connection is dead after {DeadAfter}, before two heartbeats sent every {HeartbeatInterval} could arrive.");
        }

        if (DeadAfterUnderDebugger < DeadAfter)
        {
            throw new ArgumentException($"The delay under a debugger ({DeadAfterUnderDebugger}) is shorter than the normal one ({DeadAfter}).");
        }

        if (DeadAfterUnderDebugger > _largestAnnounced)
        {
            throw new ArgumentException($"A connection cannot announce a delay longer than {_largestAnnounced}.");
        }
    }
}
