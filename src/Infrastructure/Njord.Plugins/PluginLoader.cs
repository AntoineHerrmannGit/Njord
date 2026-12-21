using System.Reflection;
using Njord.Plugins.Abstractions;

namespace Njord.Plugins;

/// <summary>
/// Loads the plugins of a process from its plugins folder: one subfolder per plugin, with its <c>plugin.json</c>, its
/// assembly and its private dependencies. A plugin that cannot be loaded is reported and skipped; the others load.
/// </summary>
public static class PluginLoader
{
    /// <summary>Loads the plugins of <paramref name="folder"/> meant for <paramref name="process"/>, such as <c>Host</c>.</summary>
    public static PluginLoadReport Load(string folder, string process)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        ArgumentException.ThrowIfNullOrWhiteSpace(process);
        var fullFolder = Path.GetFullPath(folder);
        var loaded = new List<LoadedPlugin>();
        var failures = new List<PluginLoadFailure>();
        if (!Directory.Exists(fullFolder))
        {
            return new PluginLoadReport(fullFolder, loaded, failures);
        }

        foreach (var pluginFolder in Directory.EnumerateDirectories(fullFolder).Order(StringComparer.Ordinal))
        {
            try
            {
                var plugin = LoadPlugin(pluginFolder, process);
                if (plugin is not null)
                {
                    loaded.Add(plugin);
                }
            }
            catch (Exception exception) when (exception is InvalidDataException or IOException or BadImageFormatException or TypeLoadException)
            {
                failures.Add(new PluginLoadFailure(pluginFolder, exception.Message));
            }
        }

        var duplicates = loaded.GroupBy(plugin => plugin.Manifest.Id, StringComparer.OrdinalIgnoreCase).Where(group => group.Count() > 1).ToList();
        foreach (var duplicate in duplicates)
        {
            foreach (var plugin in duplicate)
            {
                loaded.Remove(plugin);
                failures.Add(new PluginLoadFailure(plugin.Folder, $"Two plugins have the id '{duplicate.Key}': neither is loaded."));
            }
        }

        return new PluginLoadReport(fullFolder, loaded, failures);
    }

    private static LoadedPlugin? LoadPlugin(string pluginFolder, string process)
    {
        var manifestPath = Path.Combine(pluginFolder, PluginManifestReader.FileName);
        if (!File.Exists(manifestPath))
        {
            throw new InvalidDataException($"{pluginFolder} has no {PluginManifestReader.FileName}.");
        }

        var manifest = PluginManifestReader.Read(manifestPath);
        if (!manifest.Processes.Contains(process, StringComparer.OrdinalIgnoreCase))
        {
            return null;
        }

        var assemblyPath = Path.Combine(pluginFolder, manifest.Assembly);
        if (!File.Exists(assemblyPath))
        {
            throw new InvalidDataException($"{pluginFolder} has no assembly {manifest.Assembly}.");
        }

        var context = new PluginLoadContext(manifest.Id, assemblyPath);
        var assembly = context.LoadFromAssemblyPath(assemblyPath);
        return new LoadedPlugin(manifest, pluginFolder, FindRegistration(assembly, manifest));
    }

    private static Type FindRegistration(Assembly assembly, PluginManifest manifest)
    {
        var type = assembly.GetType(manifest.Registration, throwOnError: false);
        if (type is null || !type.IsPublic || type.IsAbstract || type.IsInterface || type.GetConstructor(Type.EmptyTypes) is null)
        {
            throw new InvalidDataException(
                $"The plugin '{manifest.Id}' has no public concrete type {manifest.Registration} with a constructor without parameter.");
        }

        if (!typeof(IPluginRegistration).IsAssignableFrom(type))
        {
            throw new InvalidDataException($"The registration {manifest.Registration} of the plugin '{manifest.Id}' is no {nameof(IPluginRegistration)}.");
        }

        return type;
    }
}
