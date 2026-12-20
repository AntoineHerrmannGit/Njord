using Njord.Bus.Sockets;

namespace Njord.Bus.Tests.Sockets;

public sealed class BusReconnectionTests
{
    private const double NoJitter = 0.5;

    [Fact]
    public void Waits_double_from_100_ms_up_to_5_s()
    {
        // Given
        var reconnection = BusReconnection.Default;

        // When
        var delays = Enumerable.Range(1, 9).Select(failed => reconnection.DelayAfter(failed, NoJitter).TotalMilliseconds);

        // Then
        Assert.Equal([100, 200, 400, 800, 1_600, 3_200, 5_000, 5_000, 5_000], delays);
    }

    [Fact]
    public void Jitter_shortens_or_lengthens_a_wait_by_up_to_a_fifth()
    {
        // Given
        var reconnection = BusReconnection.Default;

        // Then
        Assert.Equal(80, reconnection.DelayAfter(1, 0).TotalMilliseconds, precision: 6);
        Assert.Equal(120, reconnection.DelayAfter(1, 1).TotalMilliseconds, precision: 6);
        Assert.Equal(4_000, reconnection.DelayAfter(50, 0).TotalMilliseconds, precision: 6);
    }

    [Fact]
    public void Wait_exists_only_after_a_failed_attempt()
        => Assert.Throws<ArgumentOutOfRangeException>(() => BusReconnection.Default.DelayAfter(0, NoJitter));

    [Theory]
    [InlineData(0, 5_000, 0.2)]
    [InlineData(100, 50, 0.2)]
    [InlineData(100, 5_000, -0.1)]
    [InlineData(100, 5_000, 1.5)]
    public void Inconsistent_settings_are_rejected(int initialMilliseconds, int maximumMilliseconds, double jitterRatio)
    {
        // Given
        var reconnection = new BusReconnection
        {
            InitialDelay = TimeSpan.FromMilliseconds(initialMilliseconds),
            MaximumDelay = TimeSpan.FromMilliseconds(maximumMilliseconds),
            JitterRatio = jitterRatio,
        };

        // Then
        Assert.Throws<ArgumentException>(reconnection.Validate);
    }
}
