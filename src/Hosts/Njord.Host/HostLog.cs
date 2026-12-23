using Microsoft.Extensions.Logging;
using Njord.Bus.Sockets;
using Njord.Contracts.Backtests;
using Njord.Contracts.History;
using Njord.Contracts.Reference;
using Njord.Data.Rates;
using Njord.Domain.MarketData;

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

    [LoggerMessage(EventId = 3004, Level = LogLevel.Error, Message = "The plugin in '{Folder}' was left out: {Reason}")]
    public static partial void PluginFailed(ILogger logger, string folder, string reason);

    [LoggerMessage(EventId = 3007, Level = LogLevel.Warning, Message = "No plugin in '{Folder}': the history has no data provider.")]
    public static partial void NoPlugin(ILogger logger, string folder);

    [LoggerMessage(EventId = 3009, Level = LogLevel.Information, Message = "History load {LoadId} started: {Series} from {FirstDay} to {LastDay}.")]
    public static partial void HistoryLoadStarted(ILogger logger, Guid loadId, SeriesKey series, DateOnly firstDay, DateOnly lastDay);

    [LoggerMessage(EventId = 3010, Level = LogLevel.Information, Message = "History load {LoadId} finished: {Outcome}. {Reason}")]
    public static partial void HistoryLoadFinished(ILogger logger, Guid loadId, HistoryLoadOutcome outcome, string? reason);

    [LoggerMessage(EventId = 3011, Level = LogLevel.Error, Message = "History load {LoadId} failed.")]
    public static partial void HistoryLoadFailed(ILogger logger, Guid loadId, Exception exception);

    [LoggerMessage(EventId = 3012, Level = LogLevel.Warning, Message = "History load {LoadId} rejected: {Reason}")]
    public static partial void HistoryLoadRejected(ILogger logger, Guid loadId, string reason);

    [LoggerMessage(EventId = 3013, Level = LogLevel.Information, Message = "Import {ImportId} started: {Request} from {Source}.")]
    public static partial void InstrumentImportStarted(ILogger logger, Guid importId, string request, DataSource source);

    [LoggerMessage(EventId = 3014, Level = LogLevel.Information, Message = "Import {ImportId} finished: {Outcome}, {ImportedCount} imported, {RefusedCount} refused. {Reason}")]
    public static partial void InstrumentImportFinished(ILogger logger, Guid importId, InstrumentImportOutcome outcome, int importedCount, int refusedCount, string? reason);

    [LoggerMessage(EventId = 3015, Level = LogLevel.Error, Message = "Import {ImportId} failed.")]
    public static partial void InstrumentImportFailed(ILogger logger, Guid importId, Exception exception);

    [LoggerMessage(EventId = 3016, Level = LogLevel.Warning, Message = "Import {ImportId} rejected: {Reason}")]
    public static partial void InstrumentImportRejected(ILogger logger, Guid importId, string reason);

    [LoggerMessage(EventId = 3017, Level = LogLevel.Information, Message = "Corporate actions {UpdateId} of {Symbol} from {Source}: {Outcome}, {AddedCount} added. {Reason}")]
    public static partial void CorporateActionsUpdated(ILogger logger, Guid updateId, string symbol, DataSource source, CorporateActionUpdateOutcome outcome, int addedCount, string? reason);

    [LoggerMessage(EventId = 3018, Level = LogLevel.Error, Message = "Update of corporate actions {UpdateId} failed.")]
    public static partial void CorporateActionUpdateFailed(ILogger logger, Guid updateId, Exception exception);

    [LoggerMessage(EventId = 3019, Level = LogLevel.Warning, Message = "Update of corporate actions {UpdateId} rejected: {Reason}")]
    public static partial void CorporateActionUpdateRejected(ILogger logger, Guid updateId, string reason);

    [LoggerMessage(EventId = 3020, Level = LogLevel.Information, Message = "Rate curve {Curve}: {AddedCount} days added, {RevisedCount} revised, up to {LastDay}.")]
    public static partial void RateCurveUpdated(ILogger logger, RateCurveId curve, int addedCount, int revisedCount, DateOnly? lastDay);

    [LoggerMessage(EventId = 3021, Level = LogLevel.Warning, Message = "Rate curve {Curve} not updated, asked again in an hour: {Reason}")]
    public static partial void RateCurveNotUpdated(ILogger logger, RateCurveId curve, string reason);

    [LoggerMessage(EventId = 3022, Level = LogLevel.Error, Message = "Update of the rate curve {Curve} failed.")]
    public static partial void RateCurveUpdateFailed(ILogger logger, RateCurveId curve, Exception exception);

    [LoggerMessage(EventId = 3023, Level = LogLevel.Information, Message = "Backtest {BacktestId} started.")]
    public static partial void BacktestStarted(ILogger logger, Guid backtestId);

    [LoggerMessage(EventId = 3024, Level = LogLevel.Information, Message = "Backtest {BacktestId} finished: {Outcome}. {Problems}")]
    public static partial void BacktestFinished(ILogger logger, Guid backtestId, BacktestOutcome outcome, IReadOnlyList<string> problems);

    [LoggerMessage(EventId = 3025, Level = LogLevel.Error, Message = "Backtest {BacktestId} failed.")]
    public static partial void BacktestFailed(ILogger logger, Guid backtestId, Exception exception);

    [LoggerMessage(EventId = 3026, Level = LogLevel.Warning, Message = "Backtest {BacktestId} rejected: {Reason}")]
    public static partial void BacktestRejected(ILogger logger, Guid backtestId, string reason);
}
