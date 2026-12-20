using System.Net.Sockets;

namespace Njord.Business.Tests.Bus;

/// <summary>
/// Stands between a client and the router, on a socket path of its own, and forwards bytes both ways until the test
/// cuts it: the connections in progress are closed, and new ones refused, until the test restores it. The client sees
/// its router lost, as on a real outage, while the other processes stay connected.
/// </summary>
internal sealed class CuttableLink : IAsyncDisposable
{
    private readonly string _routerPath;
    private readonly Socket _listener = new(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
    private readonly Lock _gate = new();
    private readonly List<Socket> _open = [];
    private readonly CancellationTokenSource _stopping = new();
    private bool _isCut;
    private Task _accepting = Task.CompletedTask;

    public CuttableLink(string routerPath)
    {
        _routerPath = routerPath;
        _listener.Bind(new UnixDomainSocketEndPoint(SocketPath));
        _listener.Listen();
    }

    /// <summary>The path the client connects to instead of the router's.</summary>
    public string SocketPath { get; } = Path.Combine(Path.GetTempPath(), $"njord-{Guid.NewGuid():N}"[..14] + ".sock");

    public void Start()
        => _accepting = Task.Run(AcceptAsync);

    /// <summary>Closes the connections in progress, and refuses new ones until <see cref="Restore"/>.</summary>
    public void Cut()
    {
        lock (_gate)
        {
            _isCut = true;
            foreach (var socket in _open)
            {
                Close(socket);
            }

            _open.Clear();
        }
    }

    /// <summary>Accepts and forwards connections again.</summary>
    public void Restore()
    {
        lock (_gate)
        {
            _isCut = false;
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _stopping.CancelAsync();
        Cut();
        _listener.Dispose();
        await _accepting;
        _stopping.Dispose();
        File.Delete(SocketPath);
    }

    private async Task AcceptAsync()
    {
        while (!_stopping.IsCancellationRequested)
        {
            Socket client;
            try
            {
                client = await _listener.AcceptAsync(_stopping.Token);
            }
            catch (Exception exception) when (exception is OperationCanceledException || exception is SocketException || exception is ObjectDisposedException)
            {
                return;
            }

            var router = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            lock (_gate)
            {
                if (_isCut)
                {
                    Close(client);
                    router.Dispose();
                    continue;
                }

                _open.Add(client);
                _open.Add(router);
            }

            try
            {
                await router.ConnectAsync(new UnixDomainSocketEndPoint(_routerPath), _stopping.Token);
            }
            catch (Exception exception) when (exception is OperationCanceledException || exception is SocketException || exception is ObjectDisposedException)
            {
                Close(client);
                router.Dispose();
                continue;
            }

            _ = ForwardAsync(client, router);
            _ = ForwardAsync(router, client);
        }
    }

    /// <summary>Copies bytes from one end to the other; once either end closes, closes both.</summary>
    private async Task ForwardAsync(Socket from, Socket to)
    {
        var chunk = new byte[64 * 1024];
        try
        {
            while (true)
            {
                var count = await from.ReceiveAsync(chunk, _stopping.Token);
                if (count == 0)
                {
                    break;
                }

                await to.SendAsync(chunk.AsMemory(0, count), _stopping.Token);
            }
        }
        catch (Exception exception) when (exception is OperationCanceledException || exception is SocketException || exception is ObjectDisposedException)
        {
            // Cut, or closed by an end.
        }

        Close(from);
        Close(to);
    }

    /// <summary>
    /// Ends the sending side before releasing the socket, so that the other end sees the connection end at once: a
    /// mere release is not always seen by the other end of a Unix socket on Windows.
    /// </summary>
    private static void Close(Socket socket)
    {
        try
        {
            socket.Shutdown(SocketShutdown.Send);
        }
        catch (Exception exception) when (exception is SocketException || exception is ObjectDisposedException)
        {
            // Already closed.
        }

        socket.Dispose();
    }
}
