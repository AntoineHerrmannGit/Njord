namespace Njord.Business.Tests.Bus;

/// <summary>A timer of <see cref="ManualTimeProvider"/>, one-shot or periodic.</summary>
internal sealed class ManualTimer : ITimer
{
    private readonly ManualTimeProvider _provider;
    private readonly TimerCallback _callback;
    private readonly object? _state;

    public ManualTimer(ManualTimeProvider provider, TimerCallback callback, object? state)
    {
        _provider = provider;
        _callback = callback;
        _state = state;
    }

    /// <summary>When the timer fires next; meaningful only while it is scheduled.</summary>
    public DateTimeOffset DueAt { get; set; }

    /// <summary>Period of a periodic timer; zero or infinite for a one-shot timer.</summary>
    public TimeSpan Period { get; set; }

    public bool Change(TimeSpan dueTime, TimeSpan period)
    {
        _provider.Schedule(this, dueTime, period);
        return true;
    }

    public void Fire()
        => _callback(_state);

    public void Dispose()
        => _provider.Remove(this);

    public ValueTask DisposeAsync()
    {
        Dispose();
        return ValueTask.CompletedTask;
    }
}
