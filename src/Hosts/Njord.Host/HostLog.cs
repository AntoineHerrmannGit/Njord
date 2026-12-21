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

    [LoggerMessage(EventId = 3003, Level = LogLevel.Information, Message = "Plugin '{PluginId}' {Version} loaded from '{Folder}'.")]
    public static partial void PluginLoaded(ILogger logger, string pluginId, string version, string folder);

    [LoggerMessage(EventId = 3004, Level = LogLevel.Error, Message = "The plugin in '{Folder}' could not be loaded: {Reason}")]
    public static partial void PluginFailed(ILogger logger, string folder, string reason);

    [LoggerMessage(EventId = 3005, Level = LogLevel.Information, Message = "Extension registered: {Extension}.")]
    public static partial void ExtensionRegistered(ILogger logger, string extension);

    [LoggerMessage(EventId = 3006, Level = LogLevel.Warning, Message = "Extension ignored, it implements no port of the Host: {Extension}.")]
    public static partial void ExtensionIgnored(ILogger logger, string extension);

    [LoggerMessage(EventId = 3007, Level = LogLevel.Warning, Message = "No plugin in '{Folder}': the history has no data provider.")]
    public static partial void NoPlugin(ILogger logger, string folder);

    [LoggerMessage(EventId = 3008, Level = LogLevel.Error, Message = "Extension left out, it could not be created: {Extension}")]
    public static partial void ExtensionFailed(ILogger logger, string extension);
}
