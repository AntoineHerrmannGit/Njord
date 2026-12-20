namespace Njord.Bus.Tests.Samples;

/// <summary>A time provider whose time moves only when the test advances it, so timeouts are deterministic.</summary>
internal sealed class ManualTimeProvider : TimeProvider
{
    private readonly Lock _gate = new();
    private readonly List<ManualTimer> _timers = [];
    private DateTimeOffset _now = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);

    public override long TimestampFrequency
        => TimeSpan.TicksPerSecond;

    public override DateTimeOffset GetUtcNow()
    {
        lock (_gate)
        {
            return _now;
        }
    }

    public override long GetTimestamp()
        => GetUtcNow().UtcTicks;

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = new ManualTimer(this, callback, state);
        Schedule(timer, dueTime, period);
        return timer;
    }

    /// <summary>
    /// Moves time forward, firing every timer that falls due on the way, in order: a periodic timer fires once per
    /// period elapsed, as for a process that kept running.
    /// </summary>
    public void Advance(TimeSpan duration)
    {
        DateTimeOffset target;
        lock (_gate)
        {
            target = _now + duration;
        }

        while (true)
        {
            ManualTimer? next;
            lock (_gate)
            {
                next = _timers.Where(timer => timer.DueAt <= target).MinBy(timer => timer.DueAt);
                if (next == null)
                {
                    _now = target;
                    return;
                }

                if (next.DueAt > _now)
                {
                    _now = next.DueAt;
                }

                Reschedule(next);
            }

            next.Fire();
        }
    }

    /// <summary>
    /// Moves time forward in one jump, firing each due timer once: as for a process frozen meanwhile (breakpoint,
    /// sleep), whose periodic timers did not fire during the freeze.
    /// </summary>
    public void Jump(TimeSpan duration)
    {
        List<ManualTimer> due;
        lock (_gate)
        {
            _now += duration;
            due = _timers.Where(timer => timer.DueAt <= _now).ToList();
            foreach (var timer in due)
            {
                Reschedule(timer);
            }
        }

        foreach (var timer in due)
        {
            timer.Fire();
        }
    }

    internal void Schedule(ManualTimer timer, TimeSpan dueTime, TimeSpan period)
    {
        lock (_gate)
        {
            _timers.Remove(timer);
            timer.Period = period;
            if (dueTime == Timeout.InfiniteTimeSpan)
            {
                return;
            }

            timer.DueAt = _now + dueTime;
            _timers.Add(timer);
        }
    }

    internal void Remove(ManualTimer timer)
    {
        lock (_gate)
        {
            _timers.Remove(timer);
        }
    }

    /// <summary>After a timer fired: the next period of a periodic timer, or nothing for a one-shot one.</summary>
    private void Reschedule(ManualTimer timer)
    {
        if (timer.Period > TimeSpan.Zero)
        {
            timer.DueAt = _now + timer.Period;
        }
        else
        {
            _timers.Remove(timer);
        }
    }
}
