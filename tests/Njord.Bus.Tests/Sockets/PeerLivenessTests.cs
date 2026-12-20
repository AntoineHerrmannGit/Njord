using Njord.Bus.Sockets;
using Njord.Bus.Tests.Samples;

namespace Njord.Bus.Tests.Sockets;

public sealed class PeerLivenessTests : IDisposable
{
    private static readonly TimeSpan _interval = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan _peerDeadAfter = TimeSpan.FromMinutes(1);

    private readonly ManualTimeProvider _time = new();
    private readonly List<TimeoutException> _deaths = [];
    private readonly PeerLiveness _liveness;
    private int _heartbeats;

    public PeerLivenessTests()
    {
        _liveness = new PeerLiveness(_time, _interval, _peerDeadAfter, () => _heartbeats++, _deaths.Add);
        _liveness.Start();
    }

    public void Dispose()
        => _liveness.Dispose();

    #region Heartbeats

    [Fact]
    public void Silent_end_sends_a_heartbeat_at_every_interval()
    {
        // When three intervals pass without sending
        _time.Advance(3 * _interval);

        // Then
        Assert.Equal(3, _heartbeats);
    }

    [Fact]
    public void End_that_sent_something_sends_no_heartbeat()
    {
        // Given something sent during the interval
        _liveness.OnSent();

        // When
        _time.Advance(_interval);

        // Then
        Assert.Equal(0, _heartbeats);
    }

    #endregion

    #region Death

    [Fact]
    public void Other_end_is_declared_dead_at_the_first_check_after_its_delay()
    {
        // When exactly its delay passes, then one more interval
        _time.Advance(_peerDeadAfter);
        var deathsAtTheDelay = _deaths.Count;
        _time.Advance(_interval);

        // Then
        Assert.Equal(0, deathsAtTheDelay);
        var death = Assert.Single(_deaths);
        Assert.Contains("00:01:00", death.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Anything_received_counts_the_silence_again()
    {
        // Given 55 s of silence, then a message
        _time.Advance(TimeSpan.FromSeconds(55));
        _liveness.OnReceived();

        // When 55 s more pass
        _time.Advance(TimeSpan.FromSeconds(55));

        // Then
        Assert.Empty(_deaths);
    }

    [Fact]
    public void Dead_end_is_declared_once_and_no_longer_watched()
    {
        // When far more than its delay passes
        _time.Advance(10 * _peerDeadAfter);

        // Then
        Assert.Single(_deaths);
        Assert.Equal(12, _heartbeats);
    }

    [Fact]
    public void Frozen_process_does_not_declare_the_other_end_dead()
    {
        // When this process is frozen five minutes, as on a breakpoint: its timer fires once, late
        _time.Jump(TimeSpan.FromMinutes(5));

        // Then the silence is counted again from now
        Assert.Empty(_deaths);
        _time.Advance(_peerDeadAfter);
        Assert.Empty(_deaths);
        _time.Advance(_interval);
        Assert.Single(_deaths);
    }

    [Fact]
    public void Disposed_watch_does_nothing()
    {
        // Given
        _liveness.Dispose();

        // When
        _time.Advance(10 * _peerDeadAfter);

        // Then
        Assert.Equal(0, _heartbeats);
        Assert.Empty(_deaths);
    }

    #endregion
}
