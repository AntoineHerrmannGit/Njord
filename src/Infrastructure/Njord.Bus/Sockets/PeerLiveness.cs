namespace Njord.Bus.Sockets;

/// <summary>
/// Watches the other end of a socket link. At every heartbeat interval: declares the other end dead when nothing was
/// received from it for longer than it announced, otherwise sends a heartbeat if nothing else was sent since the
/// previous check. A check that comes far too late means this process itself was frozen (breakpoint, sleep, long
/// pause): what the other end sent meanwhile may wait unread in the socket, so the silence is counted again from now.
/// </summary>
internal sealed class PeerLiveness : IDisposable
{
    private readonly TimeProvider _timeProvider;
    private readonly TimeSpan _heartbeatInterval;
    private readonly TimeSpan _peerDeadAfter;
    private readonly Action _sendHeartbeat;
    private readonly Action<TimeoutException> _onPeerDead;
    private ITimer? _timer;
    private long _lastReceived;
    private long _lastCheck;
    private int _hasSent;

    public PeerLiveness(TimeProvider timeProvider, TimeSpan heartbeatInterval, TimeSpan peerDeadAfter, Action sendHeartbeat, Action<TimeoutException> onPeerDead)
    {
        _timeProvider = timeProvider;
        _heartbeatInterval = heartbeatInterval;
        _peerDeadAfter = peerDeadAfter;
        _sendHeartbeat = sendHeartbeat;
        _onPeerDead = onPeerDead;
    }

    /// <summary>Starts watching: the silence of the other end is counted from now.</summary>
    public void Start()
    {
        var now = _timeProvider.GetTimestamp();
        Volatile.Write(ref _lastReceived, now);
        _lastCheck = now;
        _timer = _timeProvider.CreateTimer(_ => Check(), null, _heartbeatInterval, _heartbeatInterval);
    }

    /// <summary>Something arrived from the other end.</summary>
    public void OnReceived()
        => Volatile.Write(ref _lastReceived, _timeProvider.GetTimestamp());

    /// <summary>Something was queued for the other end: no heartbeat needed at the next check.</summary>
    public void OnSent()
        => Volatile.Write(ref _hasSent, 1);

    public void Dispose()
        => _timer?.Dispose();

    private void Check()
    {
        var now = _timeProvider.GetTimestamp();
        var sinceLastCheck = _timeProvider.GetElapsedTime(_lastCheck, now);
        _lastCheck = now;
        if (sinceLastCheck > 2 * _heartbeatInterval)
        {
            // This process was frozen: it cannot tell whether the other end was silent.
            Volatile.Write(ref _lastReceived, now);
        }

        var silence = _timeProvider.GetElapsedTime(Volatile.Read(ref _lastReceived), now);
        if (silence > _peerDeadAfter)
        {
            Dispose();
            _onPeerDead(new TimeoutException($"Nothing received for {silence}, while the other end asked to be considered dead after {_peerDeadAfter}."));
            return;
        }

        if (Interlocked.Exchange(ref _hasSent, 0) == 0)
        {
            _sendHeartbeat();
        }
    }
}
