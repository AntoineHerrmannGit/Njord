using Microsoft.Extensions.Logging;
using Njord.Bus.Sockets;

namespace Njord.Host;

/// <summary>Log messages of the Host process.</summary>
internal static partial class HostLog
{
    [LoggerMessage(EventId = 3001, Level = LogLevel.Information, Message = "Host ready: bus router on '{SocketPath}' for the contracts {Catalogs}.")]
    public static partial void Ready(ILogger logger, string socketPath, BusCatalogSet catalogs);

    [LoggerMessage(EventId = 3002, Level = LogLevel.Critical, Message = "The bus router could not start on '{SocketPath}': the Host stops.")]
    public static partial void RouterStartFailed(ILogger logger, string socketPath, Exception exception);
}
