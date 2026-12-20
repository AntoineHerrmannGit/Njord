namespace Njord.Bus.Sockets;

/// <summary>What became of a message offered to the send queue of a link.</summary>
internal enum EnqueueOutcome
{
    /// <summary>Queued for sending.</summary>
    Queued = 1,

    /// <summary>Refused: the queue is at its bound, the other end does not read fast enough.</summary>
    Full = 2,

    /// <summary>Refused: the link is closed.</summary>
    Closed = 3,
}
