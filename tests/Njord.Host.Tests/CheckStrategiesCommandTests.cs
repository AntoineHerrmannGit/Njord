namespace Njord.Host.Tests;

public sealed class CheckStrategiesCommandTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("njord-strategies-").FullName;
    private readonly StringWriter _output = new();

    public void Dispose()
    {
        _output.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void Command_is_asked_by_its_first_argument_only()
    {
        Assert.True(CheckStrategiesCommand.IsAsked(["check-strategies"]));
        Assert.False(CheckStrategiesCommand.IsAsked(["Trend", "check-strategies"]));
    }

    [Fact]
    public async Task Correct_strategy_is_described_with_its_version_and_its_parameters()
    {
        Write("Trend/Trend.cs", """
            public sealed class Trend : Strategy
            {
                [Parameter(Description = "Bars.", Minimum = 1, Maximum = 9.5)]
                public double Fast { get; init; } = 2.5;

                [Parameter]
                public required NjordSymbol Symbol { get; init; }
            }
            """);

        var exitCode = await RunAsync();

        Assert.Equal(CheckStrategiesCommand.Succeeded, exitCode);
        var lines = Lines();
        Assert.Matches("^Trend: correct, version [0-9a-f]{12}$", lines[0]);
        Assert.Equal(["  Trend", "    fast = 2.5, at least 1, at most 9.5: Bars.", "    symbol, required"], lines[1..]);
    }

    [Fact]
    public async Task Problems_are_told_and_the_other_strategies_are_still_checked()
    {
        Write("Bad/Bad.cs", "public sealed class Bad : Strategy\n{\n    private object _now = DateTime.Now;\n}\n");
        Write("Good, v2/Good.cs", "public sealed class Good : Strategy;");

        var exitCode = await RunAsync();

        Assert.Equal(CheckStrategiesCommand.Incorrect, exitCode);
        var lines = Lines();
        Assert.StartsWith("Bad: cannot be used, version ", lines[0], StringComparison.Ordinal);
        Assert.Contains(lines, line => line.StartsWith("  Bad/Bad.cs(3,36): error NJ0001: ", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.StartsWith("Good, v2: correct, version ", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Only_the_strategies_named_are_checked()
    {
        Write("Bad/Bad.cs", "wrong");
        Write("Good/Good.cs", "public sealed class Good : Strategy;");

        Assert.Equal(CheckStrategiesCommand.Succeeded, await RunAsync("Good"));
        Assert.Equal(2, Lines().Length);
    }

    [Fact]
    public async Task Unknown_name_and_empty_library_are_refused_with_the_folder()
    {
        Assert.Equal(CheckStrategiesCommand.Misused, await RunAsync());
        Write("Good/Good.cs", "");
        Assert.Equal(CheckStrategiesCommand.Misused, await RunAsync("Goood"));

        var folder = Path.Combine(_folder, "strategies");
        Assert.Equal([$"No strategy in {folder}: each one needs a folder there.", $"Unknown strategy: Goood. In {folder}: Good."], Lines());
    }

    [Fact]
    public async Task File_that_cannot_be_read_is_told()
    {
        Write("Good/Good.cs", "");
        await using var editor = new FileStream(Path.Combine(_folder, "strategies", "Good", "Good.cs"), FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        Assert.Equal(CheckStrategiesCommand.Incorrect, await RunAsync());
        Assert.StartsWith("Good: cannot be read. ", _output.ToString(), StringComparison.Ordinal);
    }

    private void Write(string path, string text)
    {
        var fullPath = Path.Combine(_folder, "strategies", path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        File.WriteAllText(fullPath, text);
    }

    private string[] Lines()
        => _output.ToString().Split(_output.NewLine, StringSplitOptions.RemoveEmptyEntries);

    /// <summary>Runs the command over the data folder of the test, never that of the user.</summary>
    private Task<int> RunAsync(params string[] arguments)
    {
        string[] args = ["check-strategies", .. arguments, $"--Njord:Data:Folder={_folder}", $"--Njord:PluginsFolder={Path.Combine(_folder, "no-plugins")}"];
        return CheckStrategiesCommand.RunAsync(args, _output, TestContext.Current.CancellationToken);
    }
}
