using Njord.Domain.Time;

namespace Njord.Connector.Massive;

/// <summary>
/// Keeps the calls within the limit of the plan, such as 5 a minute: each call reserves the earliest instant at which
/// it may go, so the provider waits instead of being refused.
/// </summary>
internal sealed class CallPacer
{
    private static readonly TimeSpanNs _window = TimeSpanNs.FromSeconds(60);

    private readonly int? _callsPerWindow;
    private readonly Queue<Timestamp> _recentCalls = new();
    private readonly Lock _gate = new();

    /// <summary>Allows <paramref name="callsPerMinute"/> calls in any minute; no limit when null.</summary>
    public CallPacer(int? callsPerMinute)
    {
        if (callsPerMinute is <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(callsPerMinute), callsPerMinute, "A limit of calls must be positive.");
        }

        _callsPerWindow = callsPerMinute;
    }

    /// <summary>Reserves the next call at <paramref name="now"/> or later, and says how long to wait for it.</summary>
    public TimeSpanNs Reserve(Timestamp now)
    {
        if (_callsPerWindow is null)
        {
            return TimeSpanNs.Zero;
        }

        lock (_gate)
        {
            while (_recentCalls.Count > 0 && _recentCalls.Peek() + _window <= now)
            {
                _recentCalls.Dequeue();
            }

            var callTime = now;
            if (_recentCalls.Count >= _callsPerWindow.Value)
            {
                var oldest = _recentCalls.ElementAt(_recentCalls.Count - _callsPerWindow.Value);
                callTime = oldest + _window;
            }

            _recentCalls.Enqueue(callTime);
            return callTime - now;
        }
    }
}
