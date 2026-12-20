namespace Njord.Bus.Tests;

public sealed class ConnectionWatchTests
{
    [Fact]
    public void Connected_client_may_send_and_learns_when_the_connection_is_lost()
    {
        // Given
        var watch = new ConnectionWatch(BusConnectionState.Connected);
        var lost = watch.Lost;
        Assert.True(watch.Connected.IsCompletedSuccessfully);
        Assert.False(lost.IsCompleted);

        // When
        watch.OnStateChanged(BusConnectionState.Reconnecting, "The router closed the connection.");

        // Then
        Assert.True(lost.IsCompleted);
        Assert.False(watch.Connected.IsCompleted);
    }

    [Fact]
    public void Reconnected_client_may_send_again_on_a_new_connection()
    {
        // Given a lost connection
        var watch = new ConnectionWatch(BusConnectionState.Connected);
        watch.OnStateChanged(BusConnectionState.Reconnecting, null);
        var connected = watch.Connected;

        // When
        watch.OnStateChanged(BusConnectionState.Connected, null);

        // Then
        Assert.True(connected.IsCompletedSuccessfully);
        Assert.False(watch.Lost.IsCompleted);
    }

    [Fact]
    public async Task Refused_client_stops_waiting_with_the_reason()
    {
        // Given a client waiting for its connection
        var watch = new ConnectionWatch(BusConnectionState.Connected);
        watch.OnStateChanged(BusConnectionState.Reconnecting, null);
        var connected = watch.Connected;

        // When
        watch.OnStateChanged(BusConnectionState.Refused, "The contracts differ.");

        // Then
        var refusal = await Assert.ThrowsAsync<BusDisconnectedException>(() => connected);
        Assert.Equal("The contracts differ.", refusal.Message);
    }
}
