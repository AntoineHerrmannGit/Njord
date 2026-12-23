using System.Text;
using Njord.Strategies.Library;

namespace Njord.Strategies.Tests.Library;

/// <summary>The files of strategies kept in memory, by path.</summary>
internal sealed class MemoryStrategyFiles(params (string Path, string Content)[] files) : IStrategyFiles
{
    private readonly Dictionary<string, string> _files = files.ToDictionary(file => file.Path, file => file.Content);

    public string Location
        => "memory";

    public IReadOnlyList<string> ListFolders(string folder)
        => ChildrenOf(folder).Where(child => child.Contains('/')).Select(child => child[..child.IndexOf('/')]).Distinct().ToList();

    public IReadOnlyList<string> ListFiles(string folder)
        => ChildrenOf(folder).Where(child => !child.Contains('/')).ToList();

    public Stream OpenRead(string path)
        => new MemoryStream(Encoding.UTF8.GetBytes(_files[path]));

    private IEnumerable<string> ChildrenOf(string folder)
    {
        var start = folder.Length == 0 ? "" : $"{folder}/";
        return _files.Keys.Where(path => path.StartsWith(start, StringComparison.Ordinal)).Select(path => path[start.Length..]);
    }
}
