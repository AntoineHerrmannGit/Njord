namespace Njord.Plugins;

/// <summary>A plugin loaded in its own context, with the types of its extensions.</summary>
/// <param name="Manifest">Its manifest.</param>
/// <param name="Folder">Its folder.</param>
/// <param name="Extensions">The types the process creates.</param>
public sealed record LoadedPlugin(PluginManifest Manifest, string Folder, IReadOnlyList<Type> Extensions);
