namespace Njord.Plugins;

/// <summary>What a process loaded from its plugins folder, and what it could not.</summary>
/// <param name="Folder">The plugins folder.</param>
/// <param name="Loaded">The plugins loaded for the process.</param>
/// <param name="Failures">The plugins that could not be loaded.</param>
public sealed record PluginLoadReport(string Folder, IReadOnlyList<LoadedPlugin> Loaded, IReadOnlyList<PluginLoadFailure> Failures);
