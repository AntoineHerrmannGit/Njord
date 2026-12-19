namespace Njord.Architecture.Tests.Projects;

/// <summary>Locates the repository root, identified by the solution file.</summary>
internal static class RepositoryRoot
{
    private const string SolutionFileName = "Njord.slnx";

    private static readonly Lazy<string> _path = new(Locate);

    public static string Path
        => _path.Value;

    private static string Locate()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(System.IO.Path.Combine(directory.FullName, SolutionFileName)))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException($"Repository root not found: no {SolutionFileName} above {AppContext.BaseDirectory}.");
    }
}
