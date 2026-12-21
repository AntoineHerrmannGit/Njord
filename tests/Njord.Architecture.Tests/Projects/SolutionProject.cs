namespace Njord.Architecture.Tests.Projects;

/// <summary>A production project of the solution, as declared by its project file.</summary>
/// <param name="Name">Project name, e.g. <c>Njord.Data</c>.</param>
/// <param name="Layer">Layer the project belongs to, derived from its folder.</param>
/// <param name="IsLoadedDynamically">True for plugins and connectors, which nothing may reference.</param>
/// <param name="ProjectReferences">Names of the projects referenced as assemblies.</param>
/// <param name="PackageReferences">Names of the referenced NuGet packages.</param>
/// <param name="AnalyzerReferences">Names of the projects referenced as analyzers or source generators, run at build time only.</param>
/// <param name="BuildDependencies">Names of the projects built first but never referenced as assemblies: the plugins a host ships.</param>
internal sealed record SolutionProject(
    string Name,
    Layer Layer,
    bool IsLoadedDynamically,
    IReadOnlyList<string> ProjectReferences,
    IReadOnlyList<string> PackageReferences,
    IReadOnlyList<string> AnalyzerReferences,
    IReadOnlyList<string> BuildDependencies);
