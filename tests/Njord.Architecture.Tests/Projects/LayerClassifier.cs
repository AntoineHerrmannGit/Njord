namespace Njord.Architecture.Tests.Projects;

/// <summary>Derives the layer of a project from its location under <c>src/</c>.</summary>
internal static class LayerClassifier
{
    private const string DomainProject = "Njord.Domain";
    private const string ConnectorPrefix = "Njord.Connector.";
    private const string PluginPrefix = "Njord.Plugin.";

    /// <summary>Classifies a project from its path relative to the repository root.</summary>
    /// <exception cref="InvalidOperationException">The project is in a folder no layer is mapped to.</exception>
    public static (Layer Layer, bool IsLoadedDynamically) Classify(string relativeProjectPath)
    {
        var segments = relativeProjectPath.Replace('\\', '/').Split('/');
        if (segments.Length < 3 || segments[0] != "src")
        {
            throw new InvalidOperationException($"Not a production project: {relativeProjectPath}.");
        }

        var area = segments[1];
        var name = segments[2];
        return area switch
        {
            "Core" when name == DomainProject => (Layer.Core, false),
            "Core" => (Layer.ApplicationContracts, false),
            "Modules" => (Layer.Business, false),
            "Infrastructure" => (Layer.Technical, false),
            "Ui" => (Layer.Presentation, false),
            "Hosts" => (Layer.Host, false),
            "Build" => (Layer.BuildTool, false),
            "Plugins" when name.StartsWith(ConnectorPrefix, StringComparison.Ordinal) => (Layer.Technical, true),
            "Plugins" when name.StartsWith(PluginPrefix, StringComparison.Ordinal) => (Layer.Presentation, true),
            _ => throw new InvalidOperationException(
                $"No layer mapped to {relativeProjectPath}: add the folder to LayerClassifier and to docs/02-architecture.md §6.3."),
        };
    }
}
