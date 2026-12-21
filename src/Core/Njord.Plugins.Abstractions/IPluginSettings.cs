namespace Njord.Plugins.Abstractions;

/// <summary>
/// The settings of a plugin: the section <c>Njord:Plugins:&lt;id&gt;</c> of the configuration of the process, as
/// flat keys such as <c>CallsPerMinute</c>. An extension of the plugin receives them in its constructor.
/// </summary>
public interface IPluginSettings
{
    /// <summary>The identifier of the plugin, from its manifest.</summary>
    string PluginId { get; }

    /// <summary>The value of <paramref name="key"/>, or null when it is not set.</summary>
    string? Find(string key);
}
