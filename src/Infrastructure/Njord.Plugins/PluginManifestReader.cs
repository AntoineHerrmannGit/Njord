using System.Text.Json;

namespace Njord.Plugins;

/// <summary>Reads and checks a <c>plugin.json</c>.</summary>
internal static class PluginManifestReader
{
    public const string FileName = "plugin.json";

    private static readonly JsonSerializerOptions _options = new() { PropertyNameCaseInsensitive = true };

    /// <exception cref="InvalidDataException">The manifest is not valid JSON, or lacks a field.</exception>
    public static PluginManifest Read(string path)
    {
        PluginManifest? manifest;
        try
        {
            manifest = JsonSerializer.Deserialize<PluginManifest>(File.ReadAllText(path), _options);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"{path} is not a valid plugin manifest: {exception.Message}", exception);
        }

        if (manifest is null
            || string.IsNullOrWhiteSpace(manifest.Id)
            || string.IsNullOrWhiteSpace(manifest.Version)
            || string.IsNullOrWhiteSpace(manifest.Assembly)
            || manifest.Processes is null
            || manifest.Extensions is null
            || manifest.Extensions.Count == 0)
        {
            throw new InvalidDataException($"{path} lacks an id, a version, an assembly, processes or extensions.");
        }

        if (Path.GetFileName(manifest.Assembly) != manifest.Assembly)
        {
            throw new InvalidDataException($"{path}: the assembly '{manifest.Assembly}' must be a file of the plugin's folder.");
        }

        return manifest;
    }
}
