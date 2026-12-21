namespace Njord.Storage.Backends;

/// <summary>
/// Files in a folder of the local disk. A file is written under a temporary name in its own folder, flushed, then
/// renamed: the rename is atomic, so readers see it whole or not at all. Files are opened so that they can be deleted
/// while read, on Windows as on Linux.
/// </summary>
public sealed class LocalDiskBackend : IStorageBackend
{
    /// <summary>Suffix of the files being written; a file left with it by a crash is never listed.</summary>
    public const string TemporarySuffix = ".writing";

    private readonly string _root;

    /// <summary>
    /// Creates a backend over <paramref name="root"/>. A missing root is read as empty, and created by the first file
    /// written: building the backend never touches the disk.
    /// </summary>
    public LocalDiskBackend(string root)
    {
        _root = Path.GetFullPath(root);
    }

    /// <inheritdoc />
    public IReadOnlyList<string> ListFiles(string folder)
    {
        var fullFolder = FullPath(folder);
        if (!Directory.Exists(fullFolder))
        {
            return [];
        }

        return Directory.EnumerateFiles(fullFolder)
            .Select(Path.GetFileName)
            .OfType<string>()
            .Where(name => !name.EndsWith(TemporarySuffix, StringComparison.Ordinal))
            .ToList();
    }

    /// <inheritdoc />
    public IReadOnlyList<string> ListFolders(string folder)
    {
        var fullFolder = FullPath(folder);
        if (!Directory.Exists(fullFolder))
        {
            return [];
        }

        return Directory.EnumerateDirectories(fullFolder).Select(Path.GetFileName).OfType<string>().ToList();
    }

    /// <inheritdoc />
    public Stream OpenRead(string path)
        => new FileStream(FullPath(path), FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, 1 << 16);

    /// <inheritdoc />
    public void CreateAtomically(string path, Action<Stream> write)
        => WriteAtomically(path, write, overwrite: false);

    /// <inheritdoc />
    public void ReplaceAtomically(string path, Action<Stream> write)
        => WriteAtomically(path, write, overwrite: true);

    /// <inheritdoc />
    public void Delete(string path)
    {
        var fullPath = FullPath(path);
        if (File.Exists(fullPath))
        {
            File.Delete(fullPath);
        }
    }

    private void WriteAtomically(string path, Action<Stream> write, bool overwrite)
    {
        ArgumentNullException.ThrowIfNull(write);
        var fullPath = FullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        var temporaryPath = $"{fullPath}.{Guid.NewGuid():N}{TemporarySuffix}";
        try
        {
            using (var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1 << 16))
            {
                write(stream);
                stream.Flush(flushToDisk: true);
            }

            File.Move(temporaryPath, fullPath, overwrite);
        }
        finally
        {
            File.Delete(temporaryPath);
        }
    }

    private string FullPath(string relativePath)
    {
        var segments = relativePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Any(segment => segment is "." or ".." || segment.Contains('\\', StringComparison.Ordinal)))
        {
            throw new ArgumentException($"'{relativePath}' is not a relative path inside the store.", nameof(relativePath));
        }

        return Path.Combine([_root, .. segments]);
    }
}
