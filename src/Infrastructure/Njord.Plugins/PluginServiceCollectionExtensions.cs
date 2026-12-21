using System.Reflection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Njord.Plugins.Abstractions;

namespace Njord.Plugins;

/// <summary>Registers the plugins of a process (architecture §12).</summary>
public static class PluginServiceCollectionExtensions
{
    /// <summary>Key of the folder of the plugins; empty for <c>plugins/</c> next to the process.</summary>
    public const string FolderKey = "Njord:PluginsFolder";

    /// <summary>Section holding the settings of each plugin, by its identifier.</summary>
    public const string SettingsSection = "Njord:Plugins";

    /// <summary>
    /// Loads the plugins of <paramref name="process"/> from its plugins folder, and lets each register its services,
    /// with its settings <c>Njord:Plugins:&lt;id&gt;</c>. A plugin that cannot be loaded, or whose registration fails
    /// (a malformed setting), registers nothing and is reported; the others work. Registers the
    /// <see cref="PluginLoadReport"/>, for the logs of the process.
    /// </summary>
    /// <param name="services">The services of the process.</param>
    /// <param name="configuration">The configuration of the process.</param>
    /// <param name="process">The name of the process in the manifests, such as <c>Host</c>.</param>
    public static IServiceCollection AddPlugins(this IServiceCollection services, IConfiguration configuration, string process)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        var loading = PluginLoader.Load(FolderOf(configuration), process);
        var registered = new List<LoadedPlugin>();
        var failures = new List<PluginLoadFailure>(loading.Failures);
        foreach (var plugin in loading.Loaded)
        {
            var reason = TryRegister(plugin, configuration.GetSection($"{SettingsSection}:{plugin.Manifest.Id}"), services);
            if (reason is null)
            {
                registered.Add(plugin);
            }
            else
            {
                failures.Add(new PluginLoadFailure(plugin.Folder, reason));
            }
        }

        services.AddSingleton(new PluginLoadReport(loading.Folder, registered, failures));
        return services;
    }

    private static string FolderOf(IConfiguration configuration)
    {
        var folder = configuration[FolderKey];
        if (string.IsNullOrWhiteSpace(folder))
        {
            return Path.Combine(AppContext.BaseDirectory, "plugins");
        }

        return folder;
    }

    /// <summary>Registers the services of <paramref name="plugin"/>, all or none; returns why it failed, or null.</summary>
    private static string? TryRegister(LoadedPlugin plugin, IConfiguration settings, IServiceCollection services)
    {
        var pluginServices = new ServiceCollection();
        try
        {
            var registration = (IPluginRegistration)Activator.CreateInstance(plugin.Registration)!;
            registration.Register(pluginServices, settings);
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or TargetInvocationException)
        {
            return $"The plugin '{plugin.Manifest.Id}' registered nothing: {(exception.InnerException ?? exception).Message}";
        }

        foreach (var service in pluginServices)
        {
            services.Add(service);
        }

        return null;
    }
}
