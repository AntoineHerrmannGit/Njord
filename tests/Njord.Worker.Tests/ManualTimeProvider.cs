namespace Njord.Worker.Tests;

/// <summary>A time that only moves when a test says so.</summary>
internal sealed class ManualTimeProvider : TimeProvider
{
    private long _ticks;

    public override long TimestampFrequency
        => TimeSpan.TicksPerSecond;

    public override long GetTimestamp()
        => _ticks;

    public void Advance(TimeSpan duration)
        => _ticks += duration.Ticks;
}
