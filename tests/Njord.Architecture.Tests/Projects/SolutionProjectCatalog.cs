using System.Xml.Linq;

namespace Njord.Architecture.Tests.Projects;

/// <summary>Reads every production project file under <c>src/</c>.</summary>
internal static class SolutionProjectCatalog
{
    private static readonly Lazy<IReadOnlyList<SolutionProject>> _projects = new(Load);

    public static IReadOnlyList<SolutionProject> All
        => _projects.Value;

    private static List<SolutionProject> Load()
    {
        var sourceRoot = Path.Combine(RepositoryRoot.Path, "src");
        if (!Directory.Exists(sourceRoot))
        {
            return [];
        }

        return Directory.EnumerateFiles(sourceRoot, "*.csproj", SearchOption.AllDirectories)
            .Select(Read)
            .OrderBy(project => project.Name, StringComparer.Ordinal)
            .ToList();
    }

    private static SolutionProject Read(string projectFile)
    {
        var relativePath = Path.GetRelativePath(RepositoryRoot.Path, projectFile);
        var (layer, isLoadedDynamically) = LayerClassifier.Classify(relativePath);
        var document = XDocument.Load(projectFile);

        var references = document.Descendants("ProjectReference").ToList();
        var projectReferences = references
            .Where(reference => !IsAnalyzer(reference) && !IsBuildDependency(reference))
            .Select(ProjectName)
            .ToList();
        var analyzerReferences = references
            .Where(IsAnalyzer)
            .Select(ProjectName)
            .ToList();
        var buildDependencies = references
            .Where(IsBuildDependency)
            .Select(ProjectName)
            .ToList();
        var packageReferences = document.Descendants("PackageReference")
            .Select(reference => reference.Attribute("Include")!.Value)
            .ToList();

        return new SolutionProject(
            Path.GetFileNameWithoutExtension(projectFile),
            layer,
            isLoadedDynamically,
            projectReferences,
            packageReferences,
            analyzerReferences,
            buildDependencies);
    }

    private static bool IsAnalyzer(XElement reference)
    {
        var outputItemType = reference.Attribute("OutputItemType")?.Value;
        var referencesAssembly = reference.Attribute("ReferenceOutputAssembly")?.Value;
        return outputItemType == "Analyzer" && referencesAssembly == "false";
    }

    private static bool IsBuildDependency(XElement reference)
    {
        var outputItemType = reference.Attribute("OutputItemType")?.Value;
        var referencesAssembly = reference.Attribute("ReferenceOutputAssembly")?.Value;
        return outputItemType != "Analyzer" && referencesAssembly == "false";
    }

    private static string ProjectName(XElement reference)
        => Path.GetFileNameWithoutExtension(reference.Attribute("Include")!.Value.Replace('\\', '/'));
}
