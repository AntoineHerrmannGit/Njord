namespace Njord.Bus.Tests.Samples;

/// <summary>A one-shot timer of <see cref="ManualTimeProvider"/>.</summary>
internal sealed class ManualTimer : ITimer
{
    private readonly ManualTimeProvider _provider;
    private readonly TimerCallback _callback;
    private readonly object? _state;

    public ManualTimer(ManualTimeProvider provider, TimerCallback callback, object? state, DateTimeOffset dueAt)
    {
        _provider = provider;
        _callback = callback;
        _state = state;
        DueAt = dueAt;
    }

    public DateTimeOffset DueAt { get; private set; }

    public bool Change(TimeSpan dueTime, TimeSpan period)
    {
        DueAt = _provider.GetUtcNow() + dueTime;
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
