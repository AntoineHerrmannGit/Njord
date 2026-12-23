namespace Njord.Strategies.Library;

/// <summary>
/// The files of the strategies, wherever they are kept. Paths are relative to the folder of the library, with <c>/</c>
/// as separator; an empty path is that folder.
/// </summary>
public interface IStrategyFiles
{
    /// <summary>Where they are, to tell the user.</summary>
    string Location { get; }

    /// <summary>The names of the folders directly in <paramref name="folder"/>; empty when it does not exist.</summary>
    IReadOnlyList<string> ListFolders(string folder);

    /// <summary>The names of the files directly in <paramref name="folder"/>; empty when it does not exist.</summary>
    IReadOnlyList<string> ListFiles(string folder);

    /// <summary>Opens a file for reading.</summary>
    /// <exception cref="IOException">It was just deleted, or another program is writing it.</exception>
    Stream OpenRead(string path);
}
