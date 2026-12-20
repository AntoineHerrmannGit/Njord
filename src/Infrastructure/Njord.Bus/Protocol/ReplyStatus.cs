namespace Njord.Bus.Protocol;

/// <summary>How a command or a request ended for its sender.</summary>
public enum ReplyStatus : byte
{
    /// <summary>The responder replied.</summary>
    Replied = 1,

    /// <summary>No handler or responder listens to the topic.</summary>
    NoResponder = 2,

    /// <summary>No reply arrived before the timeout.</summary>
    TimedOut = 3,

    /// <summary>The responder failed while handling the message.</summary>
    Failed = 4,

    /// <summary>
    /// The handler or responder had too many messages waiting: the message was refused at once, never handled
    /// (docs/04-protocole-bus.md §9.8). The sender may try again later.
    /// </summary>
    Busy = 5,
}
