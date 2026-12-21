using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Njord.Host;

/// <summary>Loads the plugins when the Host starts, and logs which it loaded, which extensions it registered, and what failed.</summary>
internal sealed class PluginReportService : IHostedService
{
    private readonly HostPlugins _plugins;
    private readonly ILogger<PluginReportService> _logger;

    public PluginReportService(HostPlugins plugins, ILogger<PluginReportService> logger)
    {
        _plugins = plugins;
        _logger = logger;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        foreach (var plugin in _plugins.Report.Loaded)
        {
            HostLog.PluginLoaded(_logger, plugin.Manifest.Id, plugin.Manifest.Version, plugin.Folder);
        }

        foreach (var failure in _plugins.Report.Failures)
        {
            HostLog.PluginFailed(_logger, failure.Folder, failure.Reason);
        }

        foreach (var extension in _plugins.Registered)
        {
            HostLog.ExtensionRegistered(_logger, extension);
        }

        foreach (var extension in _plugins.Failed)
        {
            HostLog.ExtensionFailed(_logger, extension);
        }

        foreach (var extension in _plugins.Ignored)
        {
            HostLog.ExtensionIgnored(_logger, extension);
        }

        if (_plugins.Report.Loaded.Count == 0 && _plugins.Report.Failures.Count == 0)
        {
            HostLog.NoPlugin(_logger, _plugins.Report.Folder);
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
        => Task.CompletedTask;
}
