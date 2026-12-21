using Njord.Storage.Backends;

namespace Njord.Storage.Tests.Backends;

public sealed class LocalDiskBackendTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();
    private readonly LocalDiskBackend _backend;

    public LocalDiskBackendTests()
    {
        _backend = new LocalDiskBackend(_folder.Path);
    }

    public void Dispose()
        => _folder.Dispose();

    [Fact]
    public void File_created_reads_back()
    {
        _backend.CreateAtomically("a/b/file.bin", stream => stream.Write([1, 2, 3]));

        using var read = _backend.OpenRead("a/b/file.bin");
        var bytes = new byte[3];
        read.ReadExactly(bytes);
        Assert.Equal([1, 2, 3], bytes);
        Assert.Equal(["file.bin"], _backend.ListFiles("a/b"));
        Assert.Equal(["b"], _backend.ListFolders("a"));
    }

    [Fact]
    public void Existing_file_is_never_overwritten()
    {
        _backend.CreateAtomically("file.bin", stream => stream.WriteByte(1));

        Assert.ThrowsAny<IOException>(() => _backend.CreateAtomically("file.bin", stream => stream.WriteByte(2)));
    }

    [Fact]
    public void Replaced_file_reads_its_new_content_and_leaves_no_temporary_file()
    {
        _backend.ReplaceAtomically("a/file.bin", stream => stream.WriteByte(1));
        _backend.ReplaceAtomically("a/file.bin", stream => stream.WriteByte(2));

        using var read = _backend.OpenRead("a/file.bin");
        Assert.Equal(2, read.ReadByte());
        Assert.Equal(["file.bin"], Directory.GetFiles(Path.Combine(_folder.Path, "a")).Select(Path.GetFileName));
    }

    [Fact]
    public void Failed_replacement_keeps_the_old_content()
    {
        _backend.ReplaceAtomically("file.bin", stream => stream.WriteByte(1));

        Assert.Throws<InvalidOperationException>(() => _backend.ReplaceAtomically("file.bin", _ => throw new InvalidOperationException("Broken writer.")));

        using var read = _backend.OpenRead("file.bin");
        Assert.Equal(1, read.ReadByte());
    }

    [Fact]
    public void Missing_root_is_created_by_the_first_file_written_only()
    {
        var root = Path.Combine(_folder.Path, "data");
        var backend = new LocalDiskBackend(root);

        Assert.False(Directory.Exists(root));
        Assert.Empty(backend.ListFolders(""));
        Assert.False(Directory.Exists(root));

        backend.CreateAtomically("file.bin", stream => stream.WriteByte(1));

        Assert.Equal(["file.bin"], backend.ListFiles(""));
    }

    [Fact]
    public void Deleting_a_file_of_a_missing_folder_does_nothing()
    {
        _backend.Delete("nowhere/file.bin");

        Assert.Empty(_backend.ListFiles("nowhere"));
    }

    [Fact]
    public void Missing_folder_lists_nothing()
    {
        Assert.Empty(_backend.ListFiles("nowhere"));
        Assert.Empty(_backend.ListFolders("nowhere"));
    }

    [Fact]
    public void Missing_file_cannot_be_opened_and_deleting_it_does_nothing()
    {
        Assert.Throws<FileNotFoundException>(() => _backend.OpenRead("missing.bin"));
        _backend.Delete("missing.bin");
    }

    [Theory]
    [InlineData("../outside.bin")]
    [InlineData("a/../../outside.bin")]
    [InlineData("a\\..\\outside.bin")]
    public void Path_out_of_the_store_is_refused(string path)
    {
        Assert.Throws<ArgumentException>(() => _backend.OpenRead(path));
    }
}
