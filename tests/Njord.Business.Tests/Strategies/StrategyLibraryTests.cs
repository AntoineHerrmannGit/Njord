using Njord.Host;
using Njord.Strategies.Library;

namespace Njord.Business.Tests.Strategies;

/// <summary>Strategies kept in folders, whose exact version is known (STRAT-06, STRAT-07).</summary>
public sealed class StrategyLibraryTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("njord-library-").FullName;

    public void Dispose()
        => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Changing_the_shared_code_changes_the_version_of_the_strategies_and_putting_it_back_restores_it()
    {
        // Given the library of the examples, and the version of one of them
        Copy(ExamplesFolder(), _folder);
        using var host = HostComposition.CreateBuilder(HostArguments(_folder)).Build();
        var library = HostComposition.StrategiesOf(host);
        var before = library.Read("Crossover")!;

        // When the shared code changes
        var shared = Path.Combine(_folder, "common", "ProtectedStrategy.cs");
        var text = File.ReadAllText(shared);
        File.WriteAllText(shared, text.Replace("= 0.01;", "= 0.02;", StringComparison.Ordinal));
        var changed = library.Read("Crossover")!;

        // Then the strategy has another version, whose default risk is the new one, and the code read before is unchanged
        Assert.NotEqual(before.Version, changed.Version);
        Assert.Equal("0.01", DefaultRiskOf(library, before));
        Assert.Equal("0.02", DefaultRiskOf(library, changed));

        // And the version comes back with the code
        File.WriteAllText(shared, text);
        Assert.Equal(before.Version, library.Read("Crossover")!.Version);
    }

    [Theory]
    [InlineData("Crossover", "fast=2;slow=4")]
    [InlineData("Breakout", "entry=5;exit=3")]
    [InlineData("Pullback", "symbol=EQ:AAPL.US;trend=20")]
    public void Examples_compile_without_a_warning_and_trade(string name, string parameters)
    {
        // Given an example of the repository
        using var host = HostComposition.CreateBuilder(HostArguments(ExamplesFolder())).Build();
        var library = HostComposition.StrategiesOf(host);
        var compilation = library.Compile(library.Read(name)!, TestContext.Current.CancellationToken);
        Assert.Empty(compilation.Problems);
        using var strategies = compilation.Strategies!;
        var values = parameters.Split(';').Select(parameter => parameter.Split('=')).ToDictionary(pair => pair[0], pair => pair[1]);
        var strategy = Assert.Single(strategies.Definitions).TryCreate(values, out var problems);
        Assert.Empty(problems);

        // When the share falls, rises for long, falls back a little, recovers, then falls
        var session = new PaperSession(strategy!);
        session.Play([.. Move(150m, -5m, 10), .. Move(100m, 5m, 20), .. Move(195m, -5m, 5), .. Move(195m, 20m, 3), .. Move(200m, -10m, 10)]);

        // Then it bought, and sold what it bought
        Assert.Contains(session.Journal, line => line.StartsWith("Buy ", StringComparison.Ordinal));
        Assert.Contains(session.Journal, line => line.StartsWith("Sell ", StringComparison.Ordinal));
        Assert.True(session.PositionOn(session.Instruments[0].Id).IsFlat);
    }

    private static string? DefaultRiskOf(StrategyLibrary library, StrategyCode code)
    {
        using var strategies = library.Compile(code, TestContext.Current.CancellationToken).Strategies!;
        return strategies.Definitions[0].Parameters.Single(parameter => parameter.Name == "risk").Default;
    }

    private static IEnumerable<decimal> Move(decimal start, decimal step, int count)
        => Enumerable.Range(0, count).Select(index => start + (step * index));

    /// <summary>The data folder is never that of the user.</summary>
    private string[] HostArguments(string strategies)
        => [$"--Njord:Data:Folder={Path.Combine(_folder, "data")}", $"--Njord:Data:StrategiesFolder={strategies}"];

    private static string ExamplesFolder()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder!.FullName, "Njord.slnx")))
        {
            folder = folder.Parent;
        }

        return Path.Combine(folder.FullName, "examples", "strategies");
    }

    private static void Copy(string source, string target)
    {
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var copy = Path.Combine(target, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.Copy(file, copy);
        }
    }
}
