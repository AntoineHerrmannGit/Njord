namespace Njord.Host.Tests;

public sealed class ImportInstrumentsCommandTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("njord-import-").FullName;
    private readonly StringWriter _output = new();

    public void Dispose()
    {
        _output.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void Command_is_asked_by_its_first_argument_only()
    {
        Assert.True(ImportInstrumentsCommand.IsAsked(["import-instruments", "EQ:AAPL.US"]));
        Assert.False(ImportInstrumentsCommand.IsAsked([]));
        Assert.False(ImportInstrumentsCommand.IsAsked(["EQ:AAPL.US", "import-instruments"]));
    }

    [Theory]
    [InlineData]
    [InlineData("--source")]
    [InlineData("--source", "massive", "EQ:AAPL.US")]
    public async Task Command_without_a_request_or_a_valid_source_is_misused(params string[] arguments)
    {
        var exitCode = await RunAsync(arguments);

        Assert.Equal(ImportInstrumentsCommand.Misused, exitCode);
        Assert.Empty(Directory.GetFileSystemEntries(_folder));
    }

    [Fact]
    public async Task Source_not_installed_is_named_with_the_installed_ones()
    {
        var exitCode = await RunAsync("--source", "OTHER", "EQ:AAPL.US");

        Assert.Equal(ImportInstrumentsCommand.Misused, exitCode);
        Assert.Contains("No provider of reference data for 'OTHER'; installed: MASSIVE.", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Connector_left_out_for_a_malformed_setting_is_told_with_the_reason()
    {
        var exitCode = await RunAsync("OPT:SPXW", "--Njord:Plugins:massive:IndexOptionRoots:SPXW=I:SPX");

        Assert.Equal(ImportInstrumentsCommand.Misused, exitCode);
        var output = _output.ToString();
        Assert.Contains("No provider of reference data is installed", output, StringComparison.Ordinal);
        Assert.Contains("Plugin left out: ", output, StringComparison.Ordinal);
        Assert.Contains("\"SPXW\": \"I:SPX\"", output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Each_request_is_told_and_a_failed_one_makes_the_command_incomplete()
    {
        var exitCode = await RunAsync("EQ:AAPL.US", "AAPL");

        Assert.Equal(ImportInstrumentsCommand.Incomplete, exitCode);
        var output = _output.ToString();
        Assert.Contains("EQ:AAPL.US: not imported. No API key for Massive", output, StringComparison.Ordinal);
        Assert.Contains("AAPL: not imported. 'AAPL' is neither a Njord symbol", output, StringComparison.Ordinal);
        Assert.False(Directory.Exists(Path.Combine(_folder, "data", "reference")));
    }

    /// <summary>Runs the command over the data folder and an empty secrets file of the test, never those of the user.</summary>
    private Task<int> RunAsync(params string[] arguments)
    {
        string[] args = ["import-instruments", .. arguments, $"--Njord:Data:Folder={Path.Combine(_folder, "data")}", $"--Njord:Data:SecretsFile={Path.Combine(_folder, "secrets.json")}"];
        return ImportInstrumentsCommand.RunAsync(args, _output, TestContext.Current.CancellationToken);
    }
}
