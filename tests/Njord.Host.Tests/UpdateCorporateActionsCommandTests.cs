namespace Njord.Host.Tests;

public sealed class UpdateCorporateActionsCommandTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("njord-actions-").FullName;
    private readonly StringWriter _output = new();

    public void Dispose()
    {
        _output.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void Command_is_asked_by_its_first_argument_only()
    {
        Assert.True(UpdateCorporateActionsCommand.IsAsked(["update-corporate-actions", "EQ:AAPL.US"]));
        Assert.False(UpdateCorporateActionsCommand.IsAsked(["EQ:AAPL.US", "update-corporate-actions"]));
    }

    [Theory]
    [InlineData]
    [InlineData("--source", "massive", "EQ:AAPL.US")]
    [InlineData("--source", "OTHER", "EQ:AAPL.US")]
    public async Task Command_without_a_symbol_or_a_known_source_is_misused(params string[] arguments)
    {
        Assert.Equal(UpdateCorporateActionsCommand.Misused, await RunAsync(arguments));
    }

    [Fact]
    public async Task Each_symbol_is_told_and_a_failed_one_makes_the_command_incomplete()
    {
        var exitCode = await RunAsync("EQ:AAPL.US", "AAPL");

        Assert.Equal(UpdateCorporateActionsCommand.Incomplete, exitCode);
        var output = _output.ToString();
        Assert.Contains("EQ:AAPL.US: not updated. ", output, StringComparison.Ordinal);
        Assert.Contains("import it first", output, StringComparison.Ordinal);
        Assert.Contains("AAPL: not updated. 'AAPL' is not a Njord symbol", output, StringComparison.Ordinal);
    }

    /// <summary>Runs the command over the data folder and an empty secrets file of the test, never those of the user.</summary>
    private Task<int> RunAsync(params string[] arguments)
    {
        string[] args = ["update-corporate-actions", .. arguments, $"--Njord:Data:Folder={Path.Combine(_folder, "data")}", $"--Njord:Data:SecretsFile={Path.Combine(_folder, "secrets.json")}"];
        return UpdateCorporateActionsCommand.RunAsync(args, _output, TestContext.Current.CancellationToken);
    }
}
