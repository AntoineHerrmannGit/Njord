using Njord.Storage.Backends;
using Njord.Strategies.Library;

namespace Njord.Storage.Strategies;

/// <summary>The strategies in a folder of the disk, which their author edits with any tool.</summary>
internal sealed class FolderStrategyFiles : IStrategyFiles
{
    private readonly LocalDiskBackend _disk;

    public FolderStrategyFiles(string folder)
    {
        Location = Path.GetFullPath(folder);
        _disk = new LocalDiskBackend(Location);
    }

    /// <inheritdoc />
    public string Location { get; }

    /// <inheritdoc />
    public IReadOnlyList<string> ListFolders(string folder)
        => _disk.ListFolders(folder);

    /// <inheritdoc />
    public IReadOnlyList<string> ListFiles(string folder)
        => _disk.ListFiles(folder);

    /// <inheritdoc />
    public Stream OpenRead(string path)
        => _disk.OpenRead(path);
}
