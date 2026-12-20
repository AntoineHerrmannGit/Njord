using Njord.Bus.Sockets;

namespace Njord.Bus.Tests.Sockets;

public sealed class BusLivenessTests
{
    [Fact]
    public void Defaults_send_a_heartbeat_after_five_seconds_and_give_up_after_a_minute()
    {
        // When
        var liveness = BusLiveness.Default;

        // Then
        Assert.Equal(TimeSpan.FromSeconds(5), liveness.HeartbeatInterval);
        Assert.Equal(TimeSpan.FromMinutes(1), liveness.DeadAfter);
        Assert.Equal(TimeSpan.FromSeconds(5), liveness.HandshakeTimeout);
        liveness.Validate();
    }

    [Fact]
    public void Process_under_a_debugger_announces_the_longer_delay()
    {
        // Given
        var liveness = new BusLiveness { DeadAfter = TimeSpan.FromMinutes(1), DeadAfterUnderDebugger = TimeSpan.FromMinutes(30) };

        // Then
        Assert.Equal(TimeSpan.FromMinutes(1), liveness.DeadAfterFor(isDebuggerAttached: false));
        Assert.Equal(TimeSpan.FromMinutes(30), liveness.DeadAfterFor(isDebuggerAttached: true));
    }

    [Theory]
    [InlineData(0, 60, 1800, 5)]
    [InlineData(5, 60, 1800, 0)]
    [InlineData(5, 9, 1800, 5)]
    [InlineData(5, 60, 30, 5)]
    [InlineData(5, 60, 5_000_000, 5)]
    public void Inconsistent_delays_are_rejected(int heartbeatSeconds, int deadAfterSeconds, int underDebuggerSeconds, int handshakeSeconds)
    {
        // Given
        var liveness = new BusLiveness
        {
            HeartbeatInterval = TimeSpan.FromSeconds(heartbeatSeconds),
            DeadAfter = TimeSpan.FromSeconds(deadAfterSeconds),
            DeadAfterUnderDebugger = TimeSpan.FromSeconds(underDebuggerSeconds),
            HandshakeTimeout = TimeSpan.FromSeconds(handshakeSeconds),
        };

        // Then
        Assert.Throws<ArgumentException>(liveness.Validate);
    }
}
