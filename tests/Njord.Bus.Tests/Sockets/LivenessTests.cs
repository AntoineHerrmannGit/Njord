using System.Net.Sockets;
using Microsoft.Extensions.Logging.Abstractions;
using Njord.Bus.Sockets;
using Njord.Bus.Tests.Samples;

namespace Njord.Bus.Tests.Sockets;

public sealed class LivenessTests : IAsyncLifetime
{
    private static readonly TimeSpan _interval = BusLiveness.Default.HeartbeatInterval;
    private static readonly TimeSpan _oneMinute = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan _patience = TimeSpan.FromSeconds(10);

    private readonly SocketBusFixture _bus = new();

    public async ValueTask InitializeAsync()
        => await _bus.StartAsync();

    public ValueTask DisposeAsync()
        => _bus.DisposeAsync();

    #region Heartbeats

    [Fact]
    public async Task Router_with_nothing_to_send_sends_heartbeats()
    {
        // Given a welcomed client
        using var client = await RawBusPeer.ConnectAsync(_bus.SocketPath);
        await client.GreetAsync(_bus.Catalogs, _oneMinute);

        // When two intervals pass, the first one covered by the welcome
        _bus.Time.Advance(2 * _interval);

        // Then
        Assert.Equal(TransportOpcode.Heartbeat, (await client.ReceiveAsync())?.Opcode);
    }

    [Fact]
    public async Task Heartbeats_of_a_client_never_disturb_the_router()
    {
        // Given a welcomed client
        using var client = await RawBusPeer.ConnectAsync(_bus.SocketPath);
        await client.GreetAsync(_bus.Catalogs, _oneMinute);

        // When it sends heartbeats along with its messages, over well more than a minute
        for (var round = 1; round <= 3; round++)
        {
            _bus.Time.Advance(TimeSpan.FromSeconds(55));
            await client.SendAsync(TransportMessage.Heartbeat());
            await client.SendAsync(TransportMessage.Flush(round));

            // Then the link consumes them: the session never sees them, and keeps serving the client
            var answer = await client.ReceiveSkippingHeartbeatsAsync();
            Assert.Equal(TransportOpcode.Flushed, answer?.Opcode);
            Assert.Equal(round, answer!.Value.FlushId);
        }
    }

    #endregion

    #region Dead clients

    [Fact]
    public async Task Silent_client_is_disconnected_after_the_delay_it_announced_not_before()
    {
        // Given a welcomed client, asking to be considered dead after a minute
        using var client = await RawBusPeer.ConnectAsync(_bus.SocketPath);
        await client.GreetAsync(_bus.Catalogs, _oneMinute);

        // When it stays silent 55 s, it is still served
        _bus.Time.Advance(TimeSpan.FromSeconds(55));
        await client.SendAsync(TransportMessage.Flush(1));
        Assert.Equal(TransportOpcode.Flushed, (await client.ReceiveSkippingHeartbeatsAsync())?.Opcode);

        // Then once silent more than a minute, the router closes the connection
        _bus.Time.Advance(TimeSpan.FromSeconds(65));
        Assert.Null(await client.ReceiveSkippingHeartbeatsAsync());
    }

    [Fact]
    public async Task Client_debugged_since_its_connection_is_kept_well_beyond_a_minute()
    {
        // Given a client under a debugger, asking to be considered dead after 30 minutes
        using var client = await RawBusPeer.ConnectAsync(_bus.SocketPath);
        await client.GreetAsync(_bus.Catalogs, TimeSpan.FromMinutes(30));

        // When it stays silent ten minutes, stopped on a breakpoint
        _bus.Time.Advance(TimeSpan.FromMinutes(10));

        // Then the router still serves it
        await client.SendAsync(TransportMessage.Flush(1));
        Assert.Equal(TransportOpcode.Flushed, (await client.ReceiveSkippingHeartbeatsAsync())?.Opcode);
    }

    [Fact]
    public async Task Client_saying_no_hello_is_disconnected_after_the_handshake_timeout()
    {
        // Given a client that connects and says nothing
        using var client = await RawBusPeer.ConnectAsync(_bus.SocketPath);
        var closed = client.ReceiveAsync();

        // When time passes, the router accepting it meanwhile
        using var patience = new CancellationTokenSource(_patience);
        while (!closed.IsCompleted)
        {
            _bus.Time.Advance(BusLiveness.Default.HandshakeTimeout);
            await Task.WhenAny(closed, Task.Delay(20, patience.Token));
        }

        // Then the router closes the connection without a word
        Assert.Null(await closed);
    }

    [Fact]
    public async Task Router_frozen_meanwhile_does_not_cut_its_clients()
    {
        // Given a welcomed client
        using var client = await RawBusPeer.ConnectAsync(_bus.SocketPath);
        await client.GreetAsync(_bus.Catalogs, _oneMinute);

        // When the router process is frozen two minutes: it cannot tell whether the client was silent
        _bus.Time.Jump(TimeSpan.FromMinutes(2));

        // Then the client is still served, and watched again from then on
        await client.SendAsync(TransportMessage.Flush(1));
        Assert.Equal(TransportOpcode.Flushed, (await client.ReceiveSkippingHeartbeatsAsync())?.Opcode);
        _bus.Time.Advance(TimeSpan.FromSeconds(65));
        Assert.Null(await client.ReceiveSkippingHeartbeatsAsync());
    }

    #endregion

    #region Dead router

    [Fact]
    public async Task Process_notices_a_router_that_stopped_answering()
    {
        // Given a process welcomed by a router that then freezes
        var socketPath = SocketBusFixture.NewSocketPath();
        using var listener = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        listener.Bind(new UnixDomainSocketEndPoint(socketPath));
        listener.Listen();
        var frozenRouter = AnswerHelloThenFreezeAsync(listener);
        var connector = new SocketBusConnector(socketPath, _bus.Catalogs, BusLiveness.Default, BusReconnection.Default, _bus.Time, NullLogger<SocketBusConnector>.Instance);
        await using var process = await BusClient.ConnectAsync(
            connector, _bus.Clock, TimeProvider.System, NullLogger<BusClient>.Instance, TestContext.Current.CancellationToken);
        using var router = await frozenRouter;

        // When the router stays silent more than the minute it announced
        _bus.Time.Advance(TimeSpan.FromSeconds(65));

        // Then the process knows its connection is lost
        await Assert.ThrowsAsync<BusDisconnectedException>(() => process.FlushAsync(TestContext.Current.CancellationToken).AsTask().WaitAsync(_patience, TestContext.Current.CancellationToken));
        File.Delete(socketPath);
    }

    #endregion

    private static async Task<RawBusPeer> AnswerHelloThenFreezeAsync(Socket listener)
    {
        var router = new RawBusPeer(await listener.AcceptAsync(TestContext.Current.CancellationToken));
        Assert.Equal(TransportOpcode.Hello, (await router.ReceiveAsync())?.Opcode);
        await router.SendAsync(TransportMessage.Welcome(_oneMinute));
        return router;
    }
}
