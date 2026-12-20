using System.IO.Pipelines;
using System.Net.Sockets;
using System.Threading.Channels;

namespace Njord.Bus.Sockets;

/// <summary>
/// Both directions of a bus socket. A reading loop cuts the incoming bytes into messages for a handler; a writing
/// loop drains a queue of outgoing messages into the socket and flushes only when the queue is empty, so that a burst
/// leaves in a few system calls while a lone message leaves at once. The queue is bounded (docs/04-protocole-bus.md
/// §9.8): a frame is refused, or waits, while the bound is reached; control messages are always admitted. Space is
/// freed once bytes reached the socket, written in batches of a bounded size, so that the write buffer holds no more
/// than the queue would. Once the handshake is done, the link watches the other end: it sends
/// heartbeats when silent and closes when the other end stays silent too long; heartbeats never reach the handler.
/// The handler learns of the closing from the reading loop, never while it handles a message.
/// </summary>
internal sealed class SocketLink : IAsyncDisposable
{
    private static readonly TimeSpan _drainTimeout = TimeSpan.FromSeconds(2);

    /// <summary>Bytes written to the buffer before it is flushed to the socket, at most, but for a single larger message.</summary>
    private const int BatchBytes = 64 * 1024;

    private readonly TimeProvider _timeProvider;
    private readonly NetworkStream _stream;
    private readonly PipeReader _reader;
    private readonly PipeWriter _writer;
    private readonly Channel<TransportMessage> _outgoing = Channel.CreateUnbounded<TransportMessage>(
        new UnboundedChannelOptions { SingleReader = true });

    private readonly SendQueueBudget _budget;
    private readonly CancellationTokenSource _stopping = new();
    private readonly Lazy<Task> _disposal;
    private Task _reading = Task.CompletedTask;
    private Task _writing = Task.CompletedTask;
    private PeerLiveness? _liveness;
    private Exception? _failure;
    private int _isClosed;

    /// <summary>
    /// Takes ownership of a connected socket; <paramref name="timeProvider"/> paces the heartbeats, and
    /// <paramref name="limits"/> bound the send queue.
    /// </summary>
    public SocketLink(Socket socket, TimeProvider timeProvider, BusQueueLimits limits)
    {
        _timeProvider = timeProvider;
        _budget = new SendQueueBudget(limits);
        _stream = new NetworkStream(socket, ownsSocket: true);
        _reader = PipeReader.Create(_stream, new StreamPipeReaderOptions(leaveOpen: true));
        _writer = PipeWriter.Create(_stream, new StreamPipeWriterOptions(leaveOpen: true));
        _disposal = new Lazy<Task>(DisposeOnceAsync);
    }

    /// <summary>Starts both loops; <paramref name="handler"/> receives the incoming messages.</summary>
    public void Start(ITransportMessageHandler handler)
    {
        _reading = Task.Run(() => ReadAsync(handler));
        _writing = Task.Run(WriteAsync);
    }

    /// <summary>Bytes and messages waiting to be written, for the logs.</summary>
    public (long Bytes, int Messages) Queued
        => (_budget.Bytes, _budget.Messages);

    /// <summary>Queues a control message for sending, whatever the bound; false when the link is closed.</summary>
    public bool TryEnqueue(TransportMessage message)
    {
        Volatile.Read(ref _liveness)?.OnSent();
        return EnqueueControl(message);
    }

    /// <summary>Queues a frame for sending if the queue is within its bound, without ever waiting.</summary>
    public EnqueueOutcome TryEnqueueWithinBound(TransportMessage message)
    {
        var size = TransportCodec.GetSize(message);
        if (!_budget.TryReserve(size))
        {
            return Volatile.Read(ref _isClosed) == 1 ? EnqueueOutcome.Closed : EnqueueOutcome.Full;
        }

        Volatile.Read(ref _liveness)?.OnSent();
        return Write(message, size) ? EnqueueOutcome.Queued : EnqueueOutcome.Closed;
    }

    /// <summary>Queues a frame for sending, waiting for room while the queue is at its bound; false when the link is closed.</summary>
    public ValueTask<bool> EnqueueAsync(TransportMessage message, CancellationToken cancellationToken)
        => EnqueueWhenRoomAsync(message, leaveHalf: false, cancellationToken);

    /// <summary>
    /// Queues a replayed frame, waiting until the queue is below half its bound: the other half stays for the frames
    /// routed meanwhile, so that a large replay never makes the client look too slow. False when the link is closed.
    /// </summary>
    public ValueTask<bool> EnqueueReplayedAsync(TransportMessage message, CancellationToken cancellationToken)
        => EnqueueWhenRoomAsync(message, leaveHalf: true, cancellationToken);

    private async ValueTask<bool> EnqueueWhenRoomAsync(TransportMessage message, bool leaveHalf, CancellationToken cancellationToken)
    {
        var size = TransportCodec.GetSize(message);
        if (!await _budget.ReserveAsync(size, leaveHalf, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        Volatile.Read(ref _liveness)?.OnSent();
        return Write(message, size);
    }

    /// <summary>Closes the link at once, dropping what is still queued; the handler learns it with <paramref name="failure"/>.</summary>
    public void Abort(Exception failure)
        => Close(failure);

    /// <summary>
    /// Starts watching the other end, once the handshake is done: heartbeat after <paramref name="heartbeatInterval"/>
    /// without sending, closing with a <see cref="TimeoutException"/> after <paramref name="peerDeadAfter"/> without
    /// receiving.
    /// </summary>
    public void WatchPeer(TimeSpan heartbeatInterval, TimeSpan peerDeadAfter)
    {
        var liveness = new PeerLiveness(
            _timeProvider, heartbeatInterval, peerDeadAfter, () => EnqueueControl(TransportMessage.Heartbeat()), Close);
        Volatile.Write(ref _liveness, liveness);
        liveness.Start();
    }

    /// <summary>Sends what is still queued, within a short delay, then closes the socket. May be called several times.</summary>
    public ValueTask DisposeAsync()
        => new(_disposal.Value);

    private async Task DisposeOnceAsync()
    {
        Volatile.Read(ref _liveness)?.Dispose();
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
                Volatile.Read(ref _liveness)?.OnReceived();
                while (TransportCodec.TryRead(ref buffer, out var message))
                {
                    if (message.Opcode != TransportOpcode.Heartbeat)
                    {
                        handler.Handle(message);
                    }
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
        handler.OnClosed(Volatile.Read(ref _failure));
    }

    private async Task WriteAsync()
    {
        Exception? failure = null;
        var queue = _outgoing.Reader;
        try
        {
            while (await queue.WaitToReadAsync(_stopping.Token).ConfigureAwait(false))
            {
                long batchBytes = 0;
                var batchMessages = 0;
                while (batchBytes < BatchBytes && queue.TryRead(out var message))
                {
                    var size = TransportCodec.GetSize(message);
                    var written = TransportCodec.Write(_writer.GetSpan(size), message);
                    _writer.Advance(written);
                    batchBytes += size;
                    batchMessages++;
                }

                var flush = await _writer.FlushAsync(_stopping.Token).ConfigureAwait(false);
                _budget.Release(batchBytes, batchMessages);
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

    /// <summary>Stops both loops, once; the reading loop then tells the handler why the link closed.</summary>
    private void Close(Exception? failure)
    {
        if (Interlocked.Exchange(ref _isClosed, 1) == 1)
        {
            return;
        }

        Volatile.Write(ref _failure, failure);
        _outgoing.Writer.TryComplete();
        _budget.Close();
        _stopping.Cancel();
    }

    private bool EnqueueControl(TransportMessage message)
    {
        var size = TransportCodec.GetSize(message);
        _budget.Reserve(size);
        return Write(message, size);
    }

    /// <summary>Hands a message whose room is reserved to the writing loop; frees the room if the link is closed.</summary>
    private bool Write(TransportMessage message, int size)
    {
        if (_outgoing.Writer.TryWrite(message))
        {
            return true;
        }

        _budget.Release(size, 1);
        return false;
    }
}
