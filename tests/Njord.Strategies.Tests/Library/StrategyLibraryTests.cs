using Njord.Strategies.Library;

namespace Njord.Strategies.Tests.Library;

public sealed class StrategyLibraryTests
{
    private static readonly (string Path, string Content)[] _files =
    [
        ("Trend/Trend.cs", "class Trend;\n"),
        ("Trend/Signals/Cross.cs", "class Cross;\n"),
        ("Trend/data/levels.csv", "100\n200\n"),
        ("Trend/data/old/Sample.cs", "not code"),
        ("common/Risk.cs", "class Risk;\n"),
        ("common/data/holidays.txt", "2026-12-25\n"),
        ("Dip/Dip.cs", "class Dip;\n"),
    ];

    [Fact]
    public void Each_folder_is_a_strategy_except_the_shared_one_and_those_of_the_tools()
    {
        var library = LibraryOf([.. _files, (".git/config", ""), ("bin/a.cs", ""), ("obj/b.cs", ""), ("readme.md", "")]);

        Assert.Equal(["Dip", "Trend"], library.ListNames());
    }

    [Fact]
    public void Code_is_that_of_the_strategy_and_the_shared_one_without_the_data()
    {
        var code = Read(_files);

        Assert.Equal(["Trend/Signals/Cross.cs", "Trend/Trend.cs", "common/Risk.cs"], code.Sources.Select(source => source.Path));
        Assert.Equal("class Trend;\n", code.Sources[1].Text);
    }

    [Fact]
    public void Compiler_receives_the_code_as_it_was_read()
    {
        var compiler = new RecordingCompiler();
        var library = new StrategyLibrary(new MemoryStrategyFiles(_files), compiler);
        var code = library.Read("Trend")!;

        library.Compile(code, TestContext.Current.CancellationToken);

        Assert.Equal("Trend", compiler.Name);
        Assert.Same(code.Sources, compiler.Sources);
    }

    [Theory]
    [InlineData("trend")]
    [InlineData("common")]
    [InlineData("Trend/Signals")]
    [InlineData("..")]
    public void Name_that_is_no_strategy_gives_nothing(string name)
        => Assert.Null(LibraryOf(_files).Read(name));

    [Theory]
    [InlineData("Trend/Trend.cs")]
    [InlineData("Trend/Signals/Cross.cs")]
    [InlineData("Trend/data/levels.csv")]
    [InlineData("Trend/data/old/Sample.cs")]
    [InlineData("common/Risk.cs")]
    [InlineData("common/data/holidays.txt")]
    public void Any_change_of_its_files_or_of_the_shared_ones_gives_another_version(string path)
    {
        var before = Read(_files).Version;

        var changed = Read([.. _files.Select(file => file.Path == path ? (path, $"{file.Content} ") : file)]);
        var removed = Read([.. _files.Where(file => file.Path != path)]);

        Assert.NotEqual(before, changed.Version);
        Assert.NotEqual(before, removed.Version);
    }

    [Fact]
    public void What_does_not_change_the_strategy_keeps_its_version()
    {
        var before = Read(_files).Version;

        // Another order, the lines of Windows, another strategy, notes, and what the tools leave.
        var after = Read(
            [
                .. _files.Reverse().Select(file => file.Path.Contains("/data/", StringComparison.Ordinal) ? file : (file.Path, file.Content.Replace("\n", "\r\n", StringComparison.Ordinal))),
                ("Other/Other.cs", "class Other;"),
                ("Trend/notes.md", "To do"),
                ("Trend/obj/Generated.cs", "class Generated;"),
                ("Trend/.vs/state", ""),
            ]).Version;

        Assert.Equal(before, after);
    }

    [Fact]
    public void Version_is_the_same_on_every_machine()
    {
        var version = Read([("Trend/Trend.cs", "class Trend;\n")]).Version;

        // Computed apart, with Python: sha256(sha256(text) + " " + path + "\n").
        Assert.Equal("a31b631241df72a19f05df5fc4c2655838d84e74cb9317e02926afc8a619c9d0", version.Fingerprint);
        Assert.Equal(version.Fingerprint[..12], version.ToString());
    }

    [Fact]
    public void Shared_and_data_folders_are_found_whatever_their_case()
    {
        var library = LibraryOf([("Trend/Trend.cs", ""), ("Trend/Data/Sample.cs", ""), ("Common/Risk.cs", "")]);

        Assert.Equal(["Trend"], library.ListNames());
        Assert.Equal(["Common/Risk.cs", "Trend/Trend.cs"], library.Read("Trend")!.Sources.Select(source => source.Path));
    }

    private static StrategyLibrary LibraryOf((string Path, string Content)[] files)
        => new(new MemoryStrategyFiles(files), new RecordingCompiler());

    private static StrategyCode Read((string Path, string Content)[] files)
        => LibraryOf(files).Read("Trend")!;
}
