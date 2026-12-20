using System.Net.Sockets;
using Njord.Bus.Sockets;

namespace Njord.Bus.Tests.Samples;

/// <summary>
/// A router that welcomes one client, then stops reading what it sends, until the test lets it read again: the
/// client's send queue fills up.
/// </summary>
internal sealed class FrozenRouter : IDisposable
{
    private readonly Socket _listener = new(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
    private RawBusPeer? _client;
    private Socket? _socket;

    public FrozenRouter(string socketPath)
    {
        SocketPath = socketPath;
        _listener.Bind(new UnixDomainSocketEndPoint(socketPath));
        _listener.Listen();
    }

    public string SocketPath { get; }

    /// <summary>The client connecting to this router.</summary>
    public Task<BusClient> Connecting { get; set; } = null!;

    /// <summary>Accepts the client, reads its hello and welcomes it; reads nothing more afterwards.</summary>
    public async Task WelcomeAsync()
    {
        _socket = await _listener.AcceptAsync(TestContext.Current.CancellationToken);
        _client = new RawBusPeer(_socket);
        Assert.Equal(TransportOpcode.Hello, (await _client.ReceiveAsync())?.Opcode);
        await _client.SendAsync(TransportMessage.Welcome(TimeSpan.FromMinutes(1)));
    }

    /// <summary>Reads and drops everything the client sends, from now on.</summary>
    public void StartDraining()
        => _ = Task.Run(async () =>
        {
            var chunk = new byte[64 * 1024];
            try
            {
                while (await _socket!.ReceiveAsync(chunk, TestContext.Current.CancellationToken) > 0)
                {
                }
            }
            catch (Exception exception) when (exception is SocketException || exception is ObjectDisposedException || exception is OperationCanceledException)
            {
                // The test is over.
            }
        });

    public void Dispose()
    {
        _client?.Dispose();
        _listener.Dispose();
        File.Delete(SocketPath);
    }
}
