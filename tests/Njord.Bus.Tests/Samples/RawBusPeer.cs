using System.Buffers;
using System.Net.Sockets;
using Njord.Bus.Sockets;

namespace Njord.Bus.Tests.Samples;

/// <summary>
/// One end of a bus socket driven message by message by a test: a client that misbehaves, falls silent or freezes,
/// or a router that stops answering. Every wait is bounded, so a regression fails instead of hanging.
/// </summary>
internal sealed class RawBusPeer : IDisposable
{
    private static readonly TimeSpan _patience = TimeSpan.FromSeconds(10);

    private readonly Socket _socket;
    private readonly byte[] _chunk = new byte[4096];
    private byte[] _pending = [];

    public RawBusPeer(Socket socket)
    {
        _socket = socket;
    }

    public static async Task<RawBusPeer> ConnectAsync(string socketPath)
    {
        var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        await socket.ConnectAsync(new UnixDomainSocketEndPoint(socketPath), TestContext.Current.CancellationToken);
        return new RawBusPeer(socket);
    }

    /// <summary>Says hello with <paramref name="catalogs"/>, asking to be considered dead after <paramref name="deadAfter"/>; returns the welcome.</summary>
    public async Task<TransportMessage> GreetAsync(BusCatalogSet catalogs, TimeSpan deadAfter)
    {
        await SendAsync(TransportMessage.Hello(TransportCodec.ProtocolVersion, deadAfter, catalogs));
        var welcome = await ReceiveAsync();
        Assert.Equal(TransportOpcode.Welcome, welcome?.Opcode);
        return welcome!.Value;
    }

    public async Task SendAsync(TransportMessage message)
    {
        var bytes = new byte[TransportCodec.GetSize(message)];
        TransportCodec.Write(bytes, message);
        await _socket.SendAsync(bytes, TestContext.Current.CancellationToken);
    }

    /// <summary>The next message, heartbeats included; null once the other end closed the connection.</summary>
    public async Task<TransportMessage?> ReceiveAsync()
    {
        using var patience = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        patience.CancelAfter(_patience);
        while (true)
        {
            var buffer = new ReadOnlySequence<byte>(_pending);
            if (TransportCodec.TryRead(ref buffer, out var message))
            {
                _pending = buffer.ToArray();
                return message;
            }

            int count;
            try
            {
                count = await _socket.ReceiveAsync(_chunk, patience.Token);
            }
            catch (SocketException)
            {
                return null;
            }

            if (count == 0)
            {
                return null;
            }

            _pending = [.. _pending, .. _chunk.AsSpan(0, count)];
        }
    }

    /// <summary>The next message other than a heartbeat; null once the other end closed the connection.</summary>
    public async Task<TransportMessage?> ReceiveSkippingHeartbeatsAsync()
    {
        while (true)
        {
            var message = await ReceiveAsync();
            if (message?.Opcode != TransportOpcode.Heartbeat)
            {
                return message;
            }
        }
    }

    public void Dispose()
        => _socket.Dispose();
}
