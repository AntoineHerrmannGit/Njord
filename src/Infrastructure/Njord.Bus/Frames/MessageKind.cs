namespace Njord.Bus.Frames;

/// <summary>What a message is for, which decides how the bus routes it.</summary>
public enum MessageKind : byte
{
    /// <summary>Something happened: delivered to every subscriber, possibly conflated.</summary>
    Event = 1,

    /// <summary>Do something: delivered to one handler, which acknowledges it.</summary>
    Command = 2,

    /// <summary>Tell me something: delivered to one responder, which replies.</summary>
    Request = 3,

    /// <summary>The answer to a command or a request, delivered to the inbox of its sender.</summary>
    Reply = 4,
}
