namespace Njord.Storage.Tests;

/// <summary>A folder of its own for a test, deleted with it.</summary>
internal sealed class TemporaryFolder : IDisposable
{
    public TemporaryFolder()
    {
        Path = Directory.CreateTempSubdirectory("njord-storage-").FullName;
    }

    public string Path { get; }

    public void Dispose()
        => Directory.Delete(Path, recursive: true);
}
