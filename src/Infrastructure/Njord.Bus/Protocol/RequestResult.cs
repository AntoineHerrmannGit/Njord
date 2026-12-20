namespace Njord.Bus.Protocol;

/// <summary>
/// Outcome of a command or a request for its sender. A missing responder, a timeout or a failing responder are
/// expected outcomes on a bus, reported here rather than thrown.
/// </summary>
/// <typeparam name="TReply">Type of the expected reply.</typeparam>
public readonly record struct RequestResult<TReply>
{
    /// <summary>The responder replied <paramref name="reply"/>.</summary>
    internal RequestResult(TReply reply)
    {
        Status = ReplyStatus.Replied;
        Reply = reply;
        Error = null;
    }

    /// <summary>No reply, for <paramref name="error"/>.</summary>
    /// <exception cref="ArgumentException"><paramref name="status"/> is <see cref="ReplyStatus.Replied"/>.</exception>
    internal RequestResult(ReplyStatus status, string error)
    {
        if (status == ReplyStatus.Replied)
        {
            throw new ArgumentException("A failure cannot have the status Replied.", nameof(status));
        }

        Status = status;
        Reply = default;
        Error = error;
    }

    /// <summary>How the command or request ended.</summary>
    public ReplyStatus Status { get; }

    /// <summary>The reply when <see cref="Status"/> is <see cref="ReplyStatus.Replied"/>; otherwise the default value.</summary>
    public TReply? Reply { get; }

    /// <summary>Why there is no reply; null when replied.</summary>
    public string? Error { get; }

    /// <summary>True when the responder replied.</summary>
    public bool IsReplied
        => Status == ReplyStatus.Replied;
}
