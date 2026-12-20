namespace Njord.Bus.Sockets;

/// <summary>
/// Counts what waits to be written to a socket, bytes and messages, against the bounds of its send queue. Space is
/// reserved when a message is queued and freed once it reached the socket, so that the bound also covers what waits
/// in the write buffer. Control messages are always admitted: they are few and small.
/// </summary>
internal sealed class SendQueueBudget
{
    private readonly BusQueueLimits _limits;
    private readonly Lock _gate = new();
    private long _bytes;
    private int _messages;
    private TaskCompletionSource? _spaceFreed;
    private bool _isClosed;

    public SendQueueBudget(BusQueueLimits limits)
    {
        _limits = limits;
    }

    /// <summary>Bytes waiting now, for the logs.</summary>
    public long Bytes
    {
        get
        {
            lock (_gate)
            {
                return _bytes;
            }
        }
    }

    /// <summary>Messages waiting now, for the logs.</summary>
    public int Messages
    {
        get
        {
            lock (_gate)
            {
                return _messages;
            }
        }
    }

    /// <summary>Reserves room for a message of <paramref name="size"/> bytes if it fits; false otherwise, or once closed.</summary>
    public bool TryReserve(int size)
    {
        lock (_gate)
        {
            return !_isClosed && TryReserveLocked(size, leaveHalf: false);
        }
    }

    /// <summary>Reserves room for a control message, whatever the bounds.</summary>
    public void Reserve(int size)
    {
        lock (_gate)
        {
            _bytes += size;
            _messages++;
        }
    }

    /// <summary>
    /// Waits until a message of <paramref name="size"/> bytes fits, then reserves room for it; false once closed. With
    /// <paramref name="leaveHalf"/>, it must fit within half the bounds, so that the other half stays for the frames
    /// routed meanwhile, which never wait.
    /// </summary>
    public async ValueTask<bool> ReserveAsync(int size, bool leaveHalf, CancellationToken cancellationToken)
    {
        while (true)
        {
            Task spaceFreed;
            lock (_gate)
            {
                if (_isClosed)
                {
                    return false;
                }

                if (TryReserveLocked(size, leaveHalf))
                {
                    return true;
                }

                _spaceFreed ??= new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                spaceFreed = _spaceFreed.Task;
            }

            await spaceFreed.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Frees the room of messages that reached the socket, or were dropped, and wakes the senders waiting.</summary>
    public void Release(long bytes, int messages)
    {
        TaskCompletionSource? spaceFreed;
        lock (_gate)
        {
            _bytes -= bytes;
            _messages -= messages;
            spaceFreed = _spaceFreed;
            _spaceFreed = null;
        }

        spaceFreed?.TrySetResult();
    }

    /// <summary>Refuses every reservation from now on, and wakes the senders waiting so that they learn it.</summary>
    public void Close()
    {
        TaskCompletionSource? spaceFreed;
        lock (_gate)
        {
            _isClosed = true;
            spaceFreed = _spaceFreed;
            _spaceFreed = null;
        }

        spaceFreed?.TrySetResult();
    }

    /// <summary>Fits within both bounds, or is alone in an empty queue, so that an oversized message still leaves.</summary>
    private bool TryReserveLocked(int size, bool leaveHalf)
    {
        var maximumBytes = leaveHalf ? _limits.MaximumBytes / 2 : _limits.MaximumBytes;
        var maximumMessages = leaveHalf ? _limits.MaximumMessages / 2 : _limits.MaximumMessages;
        var fits = _messages == 0 || (_bytes + size <= maximumBytes && _messages + 1 <= maximumMessages);
        if (fits)
        {
            _bytes += size;
            _messages++;
        }

        return fits;
    }
}
