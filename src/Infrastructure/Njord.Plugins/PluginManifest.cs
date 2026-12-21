namespace Njord.Plugins;

/// <summary>
/// The file <c>plugin.json</c> at the root of the folder of a plugin: what it is, which processes load it, and the
/// types of its extensions, each of which implements a port of a process.
/// </summary>
/// <param name="Id">Identifier, such as <c>massive</c>; also the name of its configuration section.</param>
/// <param name="Version">Version, for the logs and the provenance.</param>
/// <param name="Assembly">File name of the assembly of the plugin, in its folder.</param>
/// <param name="Processes">The processes that load it, such as <c>Host</c>.</param>
/// <param name="Extensions">Full names of the types the process creates, by constructor injection.</param>
public sealed record PluginManifest(
    string Id,
    string Version,
    string Assembly,
    IReadOnlyList<string> Processes,
    IReadOnlyList<string> Extensions);
