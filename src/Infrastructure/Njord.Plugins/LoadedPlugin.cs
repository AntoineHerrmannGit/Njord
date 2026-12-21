namespace Njord.Plugins;

/// <summary>A plugin loaded in its own context, with the type that registers its services.</summary>
/// <param name="Manifest">Its manifest.</param>
/// <param name="Folder">Its folder.</param>
/// <param name="Registration">Its <c>IPluginRegistration</c>, public, concrete, with a constructor without parameter.</param>
public sealed record LoadedPlugin(PluginManifest Manifest, string Folder, Type Registration);
