using System.Diagnostics.CodeAnalysis;
using Njord.Bus.Frames;

namespace Njord.Bus.Protocol;

/// <summary>
/// The commands the handlers of a client received, by identifier, with the reply each one got: a command received again
/// gets that same reply, or waits for it while the first copy is still being handled, without being handled twice.
/// Only in memory: a service whose commands must survive a restart of its process also checks the identifier itself
/// (<see cref="MessageContext.MessageId"/>).
/// </summary>
internal sealed class CommandDeduplicator
{
    private readonly CommandDeduplicationLimits _limits;
    private readonly TimeProvider _timeProvider;
    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, TaskCompletionSource<BusFrame>> _replies = [];
    private readonly Queue<(Guid MessageId, long ReceivedAt)> _arrivals = new();

    public CommandDeduplicator(CommandDeduplicationLimits limits, TimeProvider timeProvider)
    {
        _limits = limits;
        _timeProvider = timeProvider;
    }

    /// <summary>
    /// True for a command never received, which the caller now handles and then passes to <see cref="Complete"/> or
    /// <see cref="Abandon"/>; false for a command already received, whose reply <paramref name="earlierReply"/> gives.
    /// </summary>
    public bool TryBegin(Guid messageId, [NotNullWhen(false)] out Task<BusFrame>? earlierReply)
    {
        lock (_gate)
        {
            ForgetOldest();
            if (_replies.TryGetValue(messageId, out var earlier))
            {
                earlierReply = earlier.Task;
                return false;
            }

            _replies[messageId] = new TaskCompletionSource<BusFrame>(TaskCreationOptions.RunContinuationsAsynchronously);
            _arrivals.Enqueue((messageId, _timeProvider.GetTimestamp()));
            earlierReply = null;
            return true;
        }
    }

    /// <summary>The command is handled: copies received again get <paramref name="reply"/>.</summary>
    public void Complete(Guid messageId, BusFrame reply)
    {
        lock (_gate)
        {
            if (_replies.TryGetValue(messageId, out var pending))
            {
                pending.TrySetResult(reply);
            }
        }
    }

    /// <summary>The handling was cancelled, the client stopping: a copy received again is handled afresh.</summary>
    public void Abandon(Guid messageId)
    {
        lock (_gate)
        {
            if (_replies.Remove(messageId, out var pending))
            {
                pending.TrySetCanceled();
            }
        }
    }

    private void ForgetOldest()
    {
        while (_arrivals.Count > 0)
        {
            var (messageId, receivedAt) = _arrivals.Peek();
            var isTooOld = _timeProvider.GetElapsedTime(receivedAt) > _limits.MaximumAge;
            var isTooMany = _arrivals.Count > _limits.MaximumCommands;
            if (!isTooOld && !isTooMany)
            {
                return;
            }

            _arrivals.Dequeue();
            _replies.Remove(messageId);
        }
    }
}
