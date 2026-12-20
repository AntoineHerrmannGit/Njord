using Microsoft.Extensions.Logging;
using Njord.Bus.Frames;
using Njord.Bus.Topics;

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

    [LoggerMessage(EventId = 1004, Level = LogLevel.Warning, Message = "The reply of a responder of '{Pattern}' could not be sent: the connection to the router is closed")]
    public static partial void ReplyNotSent(ILogger logger, string pattern, Exception exception);

    [LoggerMessage(EventId = 1005, Level = LogLevel.Warning, Message = "A subscription to '{Pattern}' stopped before processing all its queued messages within {DrainTimeout}: the rest were dropped")]
    public static partial void SubscriptionNotDrained(ILogger logger, string pattern, TimeSpan drainTimeout);

    [LoggerMessage(EventId = 1006, Level = LogLevel.Warning, Message = "The router did not confirm the unsubscriptions before stopping; subscriptions stop anyway")]
    public static partial void FlushBeforeStoppingFailed(ILogger logger, Exception exception);

    [LoggerMessage(EventId = 1007, Level = LogLevel.Warning, Message = "A subscription to '{Pattern}' missed events for good: {Gap}")]
    public static partial void GapDetected(ILogger logger, string pattern, BusGap gap);

    [LoggerMessage(EventId = 1008, Level = LogLevel.Error, Message = "The gap handler of a subscription to '{Pattern}' failed")]
    public static partial void GapHandlerFailed(ILogger logger, string pattern, Exception exception);

    [LoggerMessage(EventId = 1009, Level = LogLevel.Information, Message = "A {Kind} sent on '{Topic}' is sent again: the connection was lost before its reply")]
    public static partial void SentAgain(ILogger logger, MessageKind kind, BusTopic topic);

    [LoggerMessage(EventId = 1010, Level = LogLevel.Information, Message = "A command received again on '{Topic}' gets the reply of its first copy, without being handled again")]
    public static partial void CommandReceivedAgain(ILogger logger, BusTopic topic);

    [LoggerMessage(EventId = 1011, Level = LogLevel.Warning, Message = "A subscription to '{Pattern}' fell behind: {Limit} messages wait for its handler; events are set aside and will be reported as gaps, commands and requests answered busy")]
    public static partial void SubscriptionFellBehind(ILogger logger, string pattern, int limit);

    [LoggerMessage(EventId = 1012, Level = LogLevel.Warning, Message = "A {Kind} on '{Topic}' was refused: its handler is busy")]
    public static partial void RefusedBusy(ILogger logger, MessageKind kind, BusTopic topic);
}
