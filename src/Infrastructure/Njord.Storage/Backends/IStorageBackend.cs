namespace Njord.Storage.Backends;

/// <summary>
/// Where the files of a store live: a local disk today, more volumes, a NAS or a remote store later, each a new
/// implementation (DATA-08). Paths are relative, with <c>/</c> as separator. A file appears whole or not at all, so a
/// reader, even in another process, never sees one half written.
/// </summary>
public interface IStorageBackend
{
    /// <summary>The names of the files directly in <paramref name="folder"/>; empty when the folder does not exist.</summary>
    IReadOnlyList<string> ListFiles(string folder);

    /// <summary>The names of the folders directly in <paramref name="folder"/>; empty when the folder does not exist.</summary>
    IReadOnlyList<string> ListFolders(string folder);

    /// <summary>Opens a file for reading; it can still be deleted or replaced while open.</summary>
    /// <exception cref="FileNotFoundException">The file does not exist, e.g. it was just replaced.</exception>
    Stream OpenRead(string path);

    /// <summary>
    /// Creates the file <paramref name="path"/> from what <paramref name="write"/> writes: the file appears only once
    /// written whole and flushed to the disk. Nothing appears if <paramref name="write"/> throws.
    /// </summary>
    /// <exception cref="IOException">The file already exists.</exception>
    void CreateAtomically(string path, Action<Stream> write);

    /// <summary>
    /// Writes the file <paramref name="path"/>, created or replaced, from what <paramref name="write"/> writes: readers
    /// see the old content or the new one whole, never a part. Nothing changes if <paramref name="write"/> throws.
    /// </summary>
    void ReplaceAtomically(string path, Action<Stream> write);

    /// <summary>Deletes a file; does nothing when it does not exist.</summary>
    void Delete(string path);
}
