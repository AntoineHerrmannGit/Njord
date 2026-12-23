using Njord.Strategies.Compilation;

namespace Njord.Strategies.Library;

/// <summary>
/// The strategies of the user: one folder each, and the folder <c>common</c> of the code they share. In both, the
/// folder <c>data</c> holds data, part of the version but not compiled. The folders <c>bin</c> and <c>obj</c>, those
/// starting with a dot, and the files that are neither C# nor data are left out.
/// </summary>
public sealed class StrategyLibrary(IStrategyFiles files, IStrategyCompiler compiler)
{
    private const string CommonFolder = "common";
    private const string DataFolder = "data";
    private const string CodeExtension = ".cs";

    private static readonly string[] _buildFolders = ["bin", "obj"];

    /// <summary>Where the strategies are.</summary>
    public string Location
        => files.Location;

    /// <summary>The names of the strategies, sorted; each is that of a folder.</summary>
    public IReadOnlyList<string> ListNames()
        => FoldersIn("").Where(name => !IsNamed(name, CommonFolder)).Order(StringComparer.Ordinal).ToList();

    /// <summary>Reads the code of the strategy <paramref name="name"/>; null when there is no such folder.</summary>
    /// <exception cref="IOException">A file cannot be read.</exception>
    public StrategyCode? Read(string name)
    {
        if (!ListNames().Contains(name))
        {
            return null;
        }

        var sources = new List<StrategySource>();
        var fingerprint = new StrategyFingerprint();
        foreach (var folder in FoldersIn("").Where(folder => folder == name || IsNamed(folder, CommonFolder)))
        {
            ReadCode(folder, sources, fingerprint);
            foreach (var data in FoldersIn(folder).Where(child => IsNamed(child, DataFolder)))
            {
                ReadData($"{folder}/{data}", fingerprint);
            }
        }

        var sorted = sources.OrderBy(source => source.Path, StringComparer.Ordinal).ToList();
        return new StrategyCode(name, fingerprint.ToVersion(), sorted);
    }

    /// <summary>Compiles <paramref name="code"/>, exactly as it was read; see <see cref="IStrategyCompiler.Compile"/>.</summary>
    public StrategyCompilation Compile(StrategyCode code, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(code);
        return compiler.Compile(code.Name, code.Sources, cancellationToken);
    }

    /// <summary>Reads the C# files of a strategy or of the shared code, those of its folders included, except its data.</summary>
    private void ReadCode(string root, List<StrategySource> sources, StrategyFingerprint fingerprint)
    {
        var folders = new Stack<string>([root]);
        while (folders.TryPop(out var folder))
        {
            foreach (var file in files.ListFiles(folder).Where(file => file.EndsWith(CodeExtension, StringComparison.OrdinalIgnoreCase)))
            {
                var path = $"{folder}/{file}";
                using var reader = new StreamReader(files.OpenRead(path));
                var text = reader.ReadToEnd();
                sources.Add(new StrategySource(path, text));
                fingerprint.AddText(path, text);
            }

            foreach (var child in FoldersIn(folder).Where(child => folder != root || !IsNamed(child, DataFolder)))
            {
                folders.Push($"{folder}/{child}");
            }
        }
    }

    /// <summary>Reads every file of data, those of the folders included.</summary>
    private void ReadData(string root, StrategyFingerprint fingerprint)
    {
        var folders = new Stack<string>([root]);
        while (folders.TryPop(out var folder))
        {
            foreach (var file in files.ListFiles(folder))
            {
                var path = $"{folder}/{file}";
                using var content = files.OpenRead(path);
                fingerprint.AddData(path, content);
            }

            foreach (var child in files.ListFolders(folder))
            {
                folders.Push($"{folder}/{child}");
            }
        }
    }

    private IEnumerable<string> FoldersIn(string folder)
        => files.ListFolders(folder).Where(name => !name.StartsWith('.') && !_buildFolders.Any(build => IsNamed(name, build)));

    /// <summary>Whatever the case, so that a library means the same on Windows and on Linux.</summary>
    private static bool IsNamed(string name, string expected)
        => string.Equals(name, expected, StringComparison.OrdinalIgnoreCase);
}
