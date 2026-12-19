namespace Njord.Architecture.Tests.Sources;

/// <summary>Every hand-written C# file of <c>src/</c>, <c>tests/</c> and <c>benchmarks/</c>.</summary>
internal static class SourceCatalog
{
    private static readonly string[] _roots = ["src", "tests", "benchmarks"];

    private static readonly Lazy<IReadOnlyList<SourceFile>> _files = new(Load);

    public static IReadOnlyList<SourceFile> All
        => _files.Value;

    private static List<SourceFile> Load()
    {
        var repository = Projects.RepositoryRoot.Path;
        return _roots
            .Select(root => Path.Combine(repository, root))
            .Where(Directory.Exists)
            .SelectMany(root => Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories))
            .Select(file => Path.GetRelativePath(repository, file).Replace('\\', '/'))
            .Where(path => !IsGenerated(path))
            .Select(path => SourceFile.Parse(path, File.ReadAllText(Path.Combine(repository, path))))
            .ToList();
    }

    private static bool IsGenerated(string relativePath)

        => relativePath.Contains("/obj/", StringComparison.Ordinal) || relativePath.Contains("/bin/", StringComparison.Ordinal);
}
