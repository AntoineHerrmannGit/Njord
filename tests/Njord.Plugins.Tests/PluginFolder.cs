namespace Njord.Plugins.Tests;

/// <summary>A plugins folder of its own for a test, filled with copies of the shipped Massive plugin.</summary>
internal sealed class PluginFolder : IDisposable
{
    private static readonly string _shippedMassive = System.IO.Path.Combine(AppContext.BaseDirectory, "plugins", "Njord.Connector.Massive");

    public PluginFolder()
    {
        Path = Directory.CreateTempSubdirectory("njord-plugins-").FullName;
    }

    public string Path { get; }

    /// <summary>Copies the Massive plugin into <paramref name="name"/>, and returns that folder.</summary>
    public string AddMassive(string name)
    {
        var target = System.IO.Path.Combine(Path, name);
        Directory.CreateDirectory(target);
        foreach (var file in Directory.GetFiles(_shippedMassive))
        {
            File.Copy(file, System.IO.Path.Combine(target, System.IO.Path.GetFileName(file)));
        }

        return target;
    }

    /// <summary>Replaces the manifest of the plugin in <paramref name="folder"/>.</summary>
    public static void WriteManifest(string folder, string json)
        => File.WriteAllText(System.IO.Path.Combine(folder, "plugin.json"), json);

    /// <summary>Deletes the folder if it can: on Windows, the assembly of a loaded plugin stays locked until the process ends.</summary>
    public void Dispose()
    {
        try
        {
            Directory.Delete(Path, recursive: true);
        }
        catch (UnauthorizedAccessException)
        {
            // Locked by the loaded plugin; the temporary folder is left to the system.
        }
    }
}
