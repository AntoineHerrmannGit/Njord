using System.Buffers;
using System.Net.Sockets;
using Microsoft.Extensions.Logging.Abstractions;
using Njord.Bus.Delivery;
using Njord.Bus.Frames;
using Njord.Bus.Sockets;
using Njord.Bus.Tests.Samples;
using Njord.Bus.Topics;
using Njord.Serialization;

namespace Njord.Bus.Tests.Sockets;

public sealed class HandshakeTests : IAsyncLifetime
{
    private readonly SocketBusFixture _bus = new();

    public async ValueTask InitializeAsync()
        => await _bus.StartAsync();

    public ValueTask DisposeAsync()
        => _bus.DisposeAsync();

    #region Contracts

    [Fact]
    public async Task Process_with_the_contracts_of_the_router_is_welcomed()
    {
        // When
        var client = await _bus.ConnectAsync();

        // Then it talks to the router
        await client.FlushAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Process_with_other_contracts_is_refused_with_the_difference()
    {
        // Given a process built with another version of the sample messages
        var other = new BusCatalogSet([new BusCatalogIdentity(BusContractCatalog.Identity.Name, BusContractCatalog.Fingerprint + 1)]);

        // When
        var refusal = await Assert.ThrowsAsync<BusHandshakeException>(() => ConnectAsync(other));

        // Then the reason names the catalog that differs
        Assert.Contains($"{BusContractCatalog.Identity.Name} differs", refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Process_missing_a_catalog_is_refused()
    {
        // When a process declares only the bus protocol
        var refusal = await Assert.ThrowsAsync<BusHandshakeException>(() => ConnectAsync(new BusCatalogSet([])));

        // Then
        Assert.Contains($"{BusContractCatalog.Identity.Name} is missing in the process", refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Process_with_an_extra_catalog_is_refused()
    {
        // When a process declares a catalog the router does not know
        var extra = new BusCatalogSet([BusContractCatalog.Identity, new BusCatalogIdentity("Njord.Plugin.Unknown", 0x42UL)]);
        var refusal = await Assert.ThrowsAsync<BusHandshakeException>(() => ConnectAsync(extra));

        // Then
        Assert.Contains("Njord.Plugin.Unknown is unknown to the router", refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Router_keeps_serving_the_other_processes_after_a_refusal()
    {
        // Given a welcomed subscriber, then a refused process
        var subscriber = await _bus.ConnectAsync();
        var received = new Inbox<PriceChanged>();
        subscriber.Subscribe<PriceChanged>(new TopicPattern("md.>"), DeliveryMode.EveryMessage, (price, _, _) =>
        {
            received.Add(price);
            return ValueTask.CompletedTask;
        });
        await subscriber.FlushAsync(TestContext.Current.CancellationToken);
        await Assert.ThrowsAsync<BusHandshakeException>(() => ConnectAsync(new BusCatalogSet([])));

        // When a welcomed process publishes
        var publisher = await _bus.ConnectAsync();
        await publisher.PublishAsync(new BusTopic("md.quote.1842"), new PriceChanged(7), TestContext.Current.CancellationToken);

        // Then
        Assert.Equal(7, (await received.NextAsync()).Value);
    }

    #endregion

    #region Protocol

    [Fact]
    public async Task Process_speaking_another_protocol_version_is_refused()
    {
        // Given a raw connection
        using var socket = await ConnectRawAsync();

        // When it says hello in a future version of the protocol
        await SendAsync(socket, TransportMessage.Hello(TransportCodec.ProtocolVersion + 1, _bus.Catalogs));

        // Then the router refuses it, naming both versions, and closes the connection
        var answer = await ReceiveAsync(socket);
        Assert.Equal(TransportOpcode.Rejected, answer!.Value.Opcode);
        Assert.Contains($"version {TransportCodec.ProtocolVersion + 1}", answer.Value.Reason, StringComparison.Ordinal);
        Assert.Null(await ReceiveAsync(socket));
    }

    [Fact]
    public async Task Process_that_publishes_before_saying_hello_is_disconnected()
    {
        // Given a raw connection
        using var socket = await ConnectRawAsync();

        // When it publishes without hello
        var frame = new BusFrame(BusEnvelope.Event(PriceChanged.MessageType, new BusTopic("md.quote.1842"), 1, _bus.Clock.Now), new byte[4]);
        await SendAsync(socket, TransportMessage.Publish(frame));

        // Then the router closes the connection without answering
        Assert.Null(await ReceiveAsync(socket));
    }

    #endregion

    #region Local clients

    [Fact]
    public async Task Client_inside_the_router_process_talks_with_the_other_processes()
    {
        // Given a service inside the router process, answering requests
        await using var service = await BusClient.ConnectAsync(
            _bus.Router.LocalConnector, _bus.Clock, TimeProvider.System, NullLogger<BusClient>.Instance, TestContext.Current.CancellationToken);
        service.Respond<SquareRequest, SquareReply>(new TopicPattern("math.square"), (request, _, _) =>
            ValueTask.FromResult(new SquareReply(request.Value * request.Value)));
        var process = await _bus.ConnectAsync();

        // When a process over the socket asks it
        var result = await process.RequestAsync<SquareRequest, SquareReply>(
            new BusTopic("math.square"), new SquareRequest(9), TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        // Then
        Assert.Equal(81, result.Reply!.Value);
    }

    #endregion

    private Task<BusClient> ConnectAsync(BusCatalogSet catalogs)
    {
        var connector = new SocketBusConnector(_bus.SocketPath, catalogs, NullLogger<SocketBusConnector>.Instance);
        return BusClient.ConnectAsync(connector, _bus.Clock, TimeProvider.System, NullLogger<BusClient>.Instance, TestContext.Current.CancellationToken);
    }

    private async Task<Socket> ConnectRawAsync()
    {
        var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        await socket.ConnectAsync(new UnixDomainSocketEndPoint(_bus.SocketPath), TestContext.Current.CancellationToken);
        return socket;
    }

    private static async Task SendAsync(Socket socket, TransportMessage message)
    {
        var bytes = new byte[TransportCodec.GetSize(message)];
        TransportCodec.Write(bytes, message);
        await socket.SendAsync(bytes, TestContext.Current.CancellationToken);
    }

    /// <summary>The next message from the router; null once it closed the connection.</summary>
    private static async Task<TransportMessage?> ReceiveAsync(Socket socket)
    {
        using var safety = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        safety.CancelAfter(TimeSpan.FromSeconds(10));
        var received = new List<byte>();
        var chunk = new byte[4096];
        while (true)
        {
            var buffer = new ReadOnlySequence<byte>(received.ToArray());
            if (TransportCodec.TryRead(ref buffer, out var message))
            {
                return message;
            }

            int count;
            try
            {
                count = await socket.ReceiveAsync(chunk, safety.Token);
            }
            catch (SocketException)
            {
                return null;
            }

            if (count == 0)
            {
                return null;
            }

            received.AddRange(chunk.AsSpan(0, count));
        }
    }
}
