using System.Buffers;
using System.Net.Sockets;
using Njord.Bus.Frames;
using Njord.Bus.Routing;
using Njord.Bus.Sockets;
using Njord.Bus.Topics;
using Njord.Serialization;

namespace Njord.Business.Tests.Bus;

/// <summary>
/// A process that freezes right after it joined the Host and declared one subscription: from then on it never sends
/// nor reads anything again, and never reconnects, as a deadlocked or overloaded process.
/// </summary>
internal sealed class FrozenProcess : IDisposable
{
    private static readonly TimeSpan _patience = TimeSpan.FromSeconds(10);

    private readonly Socket _socket;

    private FrozenProcess(Socket socket)
    {
        _socket = socket;
    }

    /// <summary>Joins the Host on <paramref name="socketPath"/>, subscribes, waits for the welcome, then freezes.</summary>
    public static async Task<FrozenProcess> JoinThenFreezeAsync(
        string socketPath, BusCatalogSet catalogs, TopicPattern pattern, MessageKind kind, MessageTypeId messageType)
    {
        var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        await socket.ConnectAsync(new UnixDomainSocketEndPoint(socketPath), TestContext.Current.CancellationToken);
        var process = new FrozenProcess(socket);
        await process.SendAsync(TransportMessage.Hello(TransportCodec.ProtocolVersion, TimeSpan.FromMinutes(1), catalogs));
        await process.SendAsync(TransportMessage.Subscribe(new SubscriptionRoute(1, pattern, kind, messageType)));
        await process.SendAsync(TransportMessage.Flush(1));
        await process.ReceiveUntilAsync(TransportOpcode.Flushed);
        return process;
    }

    /// <summary>
    /// Completes once the Host closed the connection: thaws only to read and drop what is left in the socket, until
    /// its end. Fails the test if the Host keeps the connection open.
    /// </summary>
    public async Task WaitUntilDisconnectedAsync()
    {
        using var patience = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        patience.CancelAfter(_patience);
        var chunk = new byte[64 * 1024];
        try
        {
            while (await _socket.ReceiveAsync(chunk, patience.Token) > 0)
            {
            }
        }
        catch (SocketException)
        {
            // Reset by the Host: disconnected as well.
        }
    }

    public void Dispose()
        => _socket.Dispose();

    private async Task SendAsync(TransportMessage message)
    {
        var bytes = new byte[TransportCodec.GetSize(message)];
        TransportCodec.Write(bytes, message);
        await _socket.SendAsync(bytes, TestContext.Current.CancellationToken);
    }

    /// <summary>Reads until <paramref name="opcode"/> arrives: the Host then has its subscription, and watches it.</summary>
    private async Task ReceiveUntilAsync(TransportOpcode opcode)
    {
        using var patience = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        patience.CancelAfter(_patience);
        var received = Array.Empty<byte>();
        var chunk = new byte[256];
        while (true)
        {
            var buffer = new ReadOnlySequence<byte>(received);
            while (TransportCodec.TryRead(ref buffer, out var message))
            {
                if (message.Opcode == opcode)
                {
                    return;
                }
            }

            received = buffer.ToArray();
            var count = await _socket.ReceiveAsync(chunk, patience.Token);
            Assert.NotEqual(0, count);
            received = [.. received, .. chunk.AsSpan(0, count)];
        }
    }
}
