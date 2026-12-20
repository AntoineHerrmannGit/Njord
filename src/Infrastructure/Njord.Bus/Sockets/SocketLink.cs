using System.IO.Pipelines;
using System.Net.Sockets;
using System.Threading.Channels;

namespace Njord.Bus.Sockets;

/// <summary>
/// Both directions of a bus socket. A reading loop cuts the incoming bytes into messages for a handler; a writing
/// loop drains a queue of outgoing messages into the socket and flushes only when the queue is empty, so that a burst
/// leaves in a few system calls while a lone message leaves at once. Enqueuing never blocks: the queue is unbounded
/// for now (docs/04-protocole-bus.md §9).
/// </summary>
internal sealed class SocketLink : IAsyncDisposable
{
    private static readonly TimeSpan _drainTimeout = TimeSpan.FromSeconds(2);

    private readonly NetworkStream _stream;
    private readonly PipeReader _reader;
    private readonly PipeWriter _writer;
    private readonly Channel<TransportMessage> _outgoing = Channel.CreateUnbounded<TransportMessage>(
        new UnboundedChannelOptions { SingleReader = true });

    private readonly CancellationTokenSource _stopping = new();
    private readonly Lazy<Task> _disposal;
    private ITransportMessageHandler? _handler;
    private Task _reading = Task.CompletedTask;
    private Task _writing = Task.CompletedTask;
    private int _isClosed;

    /// <summary>Takes ownership of a connected socket.</summary>
    public SocketLink(Socket socket)
    {
        _stream = new NetworkStream(socket, ownsSocket: true);
        _reader = PipeReader.Create(_stream, new StreamPipeReaderOptions(leaveOpen: true));
        _writer = PipeWriter.Create(_stream, new StreamPipeWriterOptions(leaveOpen: true));
        _disposal = new Lazy<Task>(DisposeOnceAsync);
    }

    /// <summary>Starts both loops; <paramref name="handler"/> receives the incoming messages.</summary>
    public void Start(ITransportMessageHandler handler)
    {
        _handler = handler;
        _reading = Task.Run(() => ReadAsync(handler));
        _writing = Task.Run(WriteAsync);
    }

    /// <summary>Queues <paramref name="message"/> for sending; false when the link is closed.</summary>
    public bool TryEnqueue(TransportMessage message)
        => _outgoing.Writer.TryWrite(message);

    /// <summary>Sends what is still queued, within a short delay, then closes the socket. May be called several times.</summary>
    public ValueTask DisposeAsync()
        => new(_disposal.Value);

    private async Task DisposeOnceAsync()
    {
        _outgoing.Writer.TryComplete();
        try
        {
            await _writing.WaitAsync(_drainTimeout).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            // The peer does not read: what is still queued is dropped.
        }

        Close(null);
        await _reading.ConfigureAwait(false);
        await _writing.ConfigureAwait(false);
        await _reader.CompleteAsync().ConfigureAwait(false);
        try
        {
            // Completing the writer sends what is still buffered, if anything.
            await _writer.CompleteAsync().ConfigureAwait(false);
        }
        catch (IOException)
        {
            // The peer is gone: nobody will read what was still buffered, it is dropped.
        }

        await _stream.DisposeAsync().ConfigureAwait(false);
        _stopping.Dispose();
    }

    private async Task ReadAsync(ITransportMessageHandler handler)
    {
        Exception? failure = null;
        try
        {
            while (true)
            {
                var result = await _reader.ReadAsync(_stopping.Token).ConfigureAwait(false);
                var buffer = result.Buffer;
                while (TransportCodec.TryRead(ref buffer, out var message))
                {
                    handler.Handle(message);
                }

                _reader.AdvanceTo(buffer.Start, buffer.End);
                if (result.IsCompleted)
                {
                    break;
                }
            }
        }
        catch (OperationCanceledException) when (_stopping.IsCancellationRequested)
        {
            // Closing.
        }
        catch (Exception exception)
        {
            failure = exception;
        }

        Close(failure);
    }

    private async Task WriteAsync()
    {
        Exception? failure = null;
        var queue = _outgoing.Reader;
        try
        {
            while (await queue.WaitToReadAsync(_stopping.Token).ConfigureAwait(false))
            {
                while (queue.TryRead(out var message))
                {
                    var size = TransportCodec.GetSize(message);
                    var written = TransportCodec.Write(_writer.GetSpan(size), message);
                    _writer.Advance(written);
                }

                var flush = await _writer.FlushAsync(_stopping.Token).ConfigureAwait(false);
                if (flush.IsCompleted)
                {
                    break;
                }
            }
        }
        catch (OperationCanceledException) when (_stopping.IsCancellationRequested)
        {
            // Closing.
        }
        catch (Exception exception)
        {
            failure = exception;
        }

        // The queue drained after DisposeAsync completed it is an orderly end: only a failure closes the link here.
        if (failure != null)
        {
            Close(failure);
        }
    }

    /// <summary>Stops both loops and tells the handler, once.</summary>
    private void Close(Exception? failure)
    {
        if (Interlocked.Exchange(ref _isClosed, 1) == 1)
        {
            return;
        }

        _outgoing.Writer.TryComplete();
        _stopping.Cancel();
        _handler?.OnClosed(failure);
    }
}
