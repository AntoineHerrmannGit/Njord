using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Njord.Plugins;

namespace Njord.Host;

/// <summary>Logs, when the Host starts, which plugins registered their services and which were left out, and why.</summary>
internal sealed class PluginReportService : IHostedService
{
    private readonly PluginLoadReport _report;
    private readonly ILogger<PluginReportService> _logger;

    public PluginReportService(PluginLoadReport report, ILogger<PluginReportService> logger)
    {
        _report = report;
        _logger = logger;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        foreach (var plugin in _report.Loaded)
        {
            HostLog.PluginLoaded(_logger, plugin.Manifest.Id, plugin.Manifest.Version, plugin.Folder);
        }

        foreach (var failure in _report.Failures)
        {
            HostLog.PluginFailed(_logger, failure.Folder, failure.Reason);
        }

        if (_report.Loaded.Count == 0 && _report.Failures.Count == 0)
        {
            HostLog.NoPlugin(_logger, _report.Folder);
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
        => Task.CompletedTask;
}
