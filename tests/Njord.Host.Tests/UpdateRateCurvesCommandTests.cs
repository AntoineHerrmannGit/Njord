namespace Njord.Host.Tests;

public sealed class UpdateRateCurvesCommandTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("njord-curves-").FullName;
    private readonly StringWriter _output = new();

    public void Dispose()
    {
        _output.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void Command_is_asked_by_its_first_argument_only()
    {
        Assert.True(UpdateRateCurvesCommand.IsAsked(["update-rate-curves"]));
        Assert.False(UpdateRateCurvesCommand.IsAsked(["EUR.ALL.ECB", "update-rate-curves"]));
    }

    [Fact]
    public async Task Unknown_curve_is_refused_before_any_download_with_the_curves_known()
    {
        var exitCode = await RunAsync("EUR.ALL.ECB", "eur.all.ecb", "--whole-history");

        Assert.Equal(UpdateRateCurvesCommand.Misused, exitCode);
        Assert.Contains(
            "Unknown curve: eur.all.ecb. Known curves: EUR.AAA.ECB, EUR.ALL.ECB, USD.GOV.FED, USD.PAR.TREASURY.",
            _output.ToString(), StringComparison.Ordinal);
        Assert.False(Directory.Exists(Path.Combine(_folder, "data")));
    }

    [Fact]
    public async Task Host_without_the_plugin_says_there_is_no_provider()
    {
        var exitCode = await RunAsync($"--Njord:PluginsFolder={Path.Combine(_folder, "no-plugins")}");

        Assert.Equal(UpdateRateCurvesCommand.Misused, exitCode);
        Assert.Contains("No provider of rate curves.", _output.ToString(), StringComparison.Ordinal);
    }

    /// <summary>Runs the command over the data folder of the test, never that of the user.</summary>
    private Task<int> RunAsync(params string[] arguments)
    {
        string[] args = ["update-rate-curves", .. arguments, $"--Njord:Data:Folder={Path.Combine(_folder, "data")}", $"--Njord:Data:SecretsFile={Path.Combine(_folder, "secrets.json")}"];
        return UpdateRateCurvesCommand.RunAsync(args, _output, TestContext.Current.CancellationToken);
    }
}
