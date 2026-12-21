namespace Njord.Plugins;

/// <summary>A plugin that could not be loaded, and why; the others load all the same.</summary>
/// <param name="Folder">The folder of the plugin.</param>
/// <param name="Reason">Why, for the logs.</param>
public sealed record PluginLoadFailure(string Folder, string Reason);
