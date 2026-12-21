using System.Reflection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Njord.Data.Sources;
using Njord.Plugins;
using Njord.Plugins.Abstractions;

namespace Njord.Host;

/// <summary>
/// The plugins of the Host, loaded from its plugins folder when first needed, and the extensions created from them by
/// constructor injection, each with the settings of its plugin (<c>Njord:Plugins:&lt;id&gt;</c>).
/// </summary>
internal sealed class HostPlugins
{
    /// <summary>The name of the Host in the manifests of the plugins.</summary>
    public const string Process = "Host";

    /// <summary>Key of the folder of the plugins; empty for <c>plugins/</c> next to the Host.</summary>
    public const string FolderKey = "Njord:PluginsFolder";

    /// <summary>Section holding the settings of each plugin, by its identifier.</summary>
    public const string SettingsSection = "Njord:Plugins";

    public HostPlugins(IConfiguration configuration, IServiceProvider services)
    {
        var folder = configuration[FolderKey];
        if (string.IsNullOrWhiteSpace(folder))
        {
            folder = Path.Combine(AppContext.BaseDirectory, "plugins");
        }

        Report = PluginLoader.Load(folder, Process);
        var providers = new List<IHistoricalDataProvider>();
        var registered = new List<string>();
        var ignored = new List<string>();
        var failed = new List<string>();
        foreach (var plugin in Report.Loaded)
        {
            var settings = SettingsOf(configuration.GetSection($"{SettingsSection}:{plugin.Manifest.Id}"), plugin.Manifest.Id);
            foreach (var extension in plugin.Extensions)
            {
                var name = $"{plugin.Manifest.Id}: {extension.FullName}";
                if (!typeof(IHistoricalDataProvider).IsAssignableFrom(extension))
                {
                    ignored.Add(name);
                    continue;
                }

                try
                {
                    providers.Add((IHistoricalDataProvider)ActivatorUtilities.CreateInstance(services, extension, settings));
                    registered.Add(name);
                }
                catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or TargetInvocationException)
                {
                    // A malformed setting or a dependency the Host lacks: the extension is left out, the others work.
                    failed.Add($"{name}: {(exception.InnerException ?? exception).Message}");
                }
            }
        }

        HistoricalDataProviders = providers;
        Registered = registered;
        Ignored = ignored;
        Failed = failed;
    }

    /// <summary>What was loaded from the plugins folder, and what failed.</summary>
    public PluginLoadReport Report { get; }

    /// <summary>The historical data providers of the plugins.</summary>
    public IReadOnlyList<IHistoricalDataProvider> HistoricalDataProviders { get; }

    /// <summary>The extensions created, as <c>plugin: type</c>.</summary>
    public IReadOnlyList<string> Registered { get; }

    /// <summary>The extensions that implement no port of the Host, as <c>plugin: type</c>.</summary>
    public IReadOnlyList<string> Ignored { get; }

    /// <summary>The extensions that could not be created, as <c>plugin: type: reason</c>.</summary>
    public IReadOnlyList<string> Failed { get; }

    private static PluginSettings SettingsOf(IConfigurationSection section, string pluginId)
    {
        var values = section.AsEnumerable(makePathsRelative: true)
            .Where(pair => pair.Value is not null)
            .Select(pair => new KeyValuePair<string, string>(pair.Key, pair.Value!));
        return new PluginSettings(pluginId, values);
    }
}
