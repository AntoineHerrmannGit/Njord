using Microsoft.Extensions.Logging;

namespace Njord.Bus;

/// <summary>Log messages of <see cref="BusClient"/>, with stable event identifiers.</summary>
internal static partial class BusClientLog
{
    [LoggerMessage(EventId = 1001, Level = LogLevel.Error, Message = "A handler of '{Pattern}' failed on a message of topic '{Topic}'")]
    public static partial void HandlerFailed(ILogger logger, string pattern, string topic, Exception exception);

    [LoggerMessage(EventId = 1002, Level = LogLevel.Error, Message = "A responder of '{Pattern}' failed on a message of topic '{Topic}'")]
    public static partial void ResponderFailed(ILogger logger, string pattern, string topic, Exception exception);

    [LoggerMessage(EventId = 1003, Level = LogLevel.Warning, Message = "Invalid reply to a message sent on '{Topic}'")]
    public static partial void InvalidReply(ILogger logger, string topic, Exception exception);
}
