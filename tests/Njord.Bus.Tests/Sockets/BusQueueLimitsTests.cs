using Njord.Bus.Sockets;

namespace Njord.Bus.Tests.Sockets;

public sealed class BusQueueLimitsTests
{
    [Fact]
    public void Defaults_bound_a_queue_to_64_mib_and_100_000_messages()
    {
        // When
        var limits = BusQueueLimits.Default;

        // Then
        Assert.Equal(64L * 1024 * 1024, limits.MaximumBytes);
        Assert.Equal(100_000, limits.MaximumMessages);
        SocketBusSettings.Default.Validate();
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(10, 0)]
    [InlineData(-1, 10)]
    public void Bounds_must_be_positive(long maximumBytes, int maximumMessages)
    {
        // Given
        var settings = new SocketBusSettings { QueueLimits = new BusQueueLimits { MaximumBytes = maximumBytes, MaximumMessages = maximumMessages } };

        // Then
        Assert.Throws<ArgumentException>(settings.Validate);
    }
}
