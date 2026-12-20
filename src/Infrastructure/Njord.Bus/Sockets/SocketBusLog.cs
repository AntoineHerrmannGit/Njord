using Microsoft.Extensions.Logging;

namespace Njord.Bus.Sockets;

/// <summary>Log messages of the bus over sockets.</summary>
internal static partial class SocketBusLog
{
    [LoggerMessage(EventId = 2001, Level = LogLevel.Information, Message = "Bus router listening on '{SocketPath}'.")]
    public static partial void RouterStarted(ILogger logger, string socketPath);

    [LoggerMessage(EventId = 2002, Level = LogLevel.Warning, Message = "Removed the socket '{SocketPath}' left by a router that stopped abruptly.")]
    public static partial void StaleSocketRemoved(ILogger logger, string socketPath);

    [LoggerMessage(EventId = 2003, Level = LogLevel.Information, Message = "Bus client {ClientNumber} connected.")]
    public static partial void ClientConnected(ILogger logger, long clientNumber);

    [LoggerMessage(EventId = 2004, Level = LogLevel.Information, Message = "Bus client {ClientNumber} disconnected.")]
    public static partial void ClientDisconnected(ILogger logger, long clientNumber);

    [LoggerMessage(EventId = 2005, Level = LogLevel.Warning, Message = "Bus client {ClientNumber} disconnected after a failure.")]
    public static partial void ClientFailed(ILogger logger, long clientNumber, Exception exception);

    [LoggerMessage(EventId = 2006, Level = LogLevel.Error, Message = "Bus router stopped accepting clients on '{SocketPath}'.")]
    public static partial void AcceptFailed(ILogger logger, string socketPath, Exception exception);

    [LoggerMessage(EventId = 2007, Level = LogLevel.Warning, Message = "Lost the connection to the bus router on '{SocketPath}': reconnecting.")]
    public static partial void RouterLost(ILogger logger, string socketPath, Exception? exception);

    [LoggerMessage(EventId = 2008, Level = LogLevel.Warning, Message = "Bus client {ClientNumber} refused: {Reason}")]
    public static partial void ClientRejected(ILogger logger, long clientNumber, string reason);

    [LoggerMessage(EventId = 2009, Level = LogLevel.Warning, Message = "Bus client {ClientNumber} said no hello within {Timeout}: disconnected")]
    public static partial void ClientSilent(ILogger logger, long clientNumber, TimeSpan timeout);

    [LoggerMessage(EventId = 2010, Level = LogLevel.Information, Message = "No bus router on '{SocketPath}' yet: waiting for it.")]
    public static partial void WaitingForRouter(ILogger logger, string socketPath, Exception exception);

    [LoggerMessage(EventId = 2011, Level = LogLevel.Information, Message = "Reconnected to the bus router on '{SocketPath}' after {Outage}, at attempt {Attempts}.")]
    public static partial void Reconnected(ILogger logger, string socketPath, TimeSpan outage, int attempts);

    [LoggerMessage(EventId = 2012, Level = LogLevel.Critical, Message = "The bus router on '{SocketPath}' refused this process at reconnection, which no longer retries: {Reason}")]
    public static partial void ReconnectionRefused(ILogger logger, string socketPath, string reason);

    [LoggerMessage(EventId = 2013, Level = LogLevel.Warning, Message = "Bus client {ClientNumber} reads too slowly, {Messages} messages and {Bytes} bytes waiting: disconnected")]
    public static partial void ClientTooSlow(ILogger logger, long clientNumber, int messages, long bytes);

    [LoggerMessage(EventId = 2014, Level = LogLevel.Information, Message = "Replayed {Events} events to bus client {ClientNumber}; {Gaps} gaps it can no longer fill")]
    public static partial void Replayed(ILogger logger, long clientNumber, int events, int gaps);
}
