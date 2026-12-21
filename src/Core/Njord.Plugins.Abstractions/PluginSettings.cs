namespace Njord.Plugins.Abstractions;

/// <summary>Settings given as a dictionary, by the process or by a test.</summary>
public sealed class PluginSettings : IPluginSettings
{
    private readonly Dictionary<string, string> _values;

    /// <summary>Settings of the plugin <paramref name="pluginId"/>; keys are case-insensitive, as in the configuration.</summary>
    public PluginSettings(string pluginId, IEnumerable<KeyValuePair<string, string>> values)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pluginId);
        ArgumentNullException.ThrowIfNull(values);
        PluginId = pluginId;
        _values = new Dictionary<string, string>(values, StringComparer.OrdinalIgnoreCase);
    }

    /// <inheritdoc />
    public string PluginId { get; }

    /// <inheritdoc />
    public string? Find(string key)
        => _values.GetValueOrDefault(key);
}
