using Njord.Strategies.Compilation;

namespace Njord.Scripting.Tests;

public sealed class StrategyCompilerTests(CompilerFixture compiler) : IClassFixture<CompilerFixture>
{
    #region Compilation

    [Fact]
    public void Files_are_compiled_together_and_give_their_strategies_and_parameters()
    {
        var compilation = compiler.Compile(
            new StrategySource("Trend.cs", """
                public sealed class Trend : TrendBase
                {
                    [Parameter(Minimum = 1)]
                    public int Fast { get; init; } = 20;
                }
                """),
            new StrategySource("Common/TrendBase.cs", "public abstract class TrendBase : Strategy;"),
            new StrategySource("Breakout.cs", "internal sealed class Breakout : Strategy;"));

        Assert.Empty(compilation.Problems);
        using var strategies = compilation.Strategies!;
        Assert.Equal(["Breakout", "Trend"], strategies.Definitions.Select(definition => definition.Name));
        Assert.Equal("fast", Assert.Single(strategies.Definitions[1].Parameters).Name);
    }

    [Fact]
    public void Examples_of_the_guide_compile_as_they_are_written()
    {
        var guide = File.ReadAllText(GuidePath());
        var examples = guide.Split("```csharp\n").Skip(1)
            .Select(block => block[..block.IndexOf("```", StringComparison.Ordinal)])
            .Where(block => block.StartsWith("public sealed class", StringComparison.Ordinal))
            .Select((block, index) => new StrategySource($"Example{index}.cs", block))
            .ToArray();

        var compilation = compiler.Compile(examples);

        Assert.Equal(2, examples.Length);
        Assert.Empty(compilation.Problems);
        using var strategies = compilation.Strategies!;
        Assert.Equal(["Dip", "Trend"], strategies.Definitions.Select(definition => definition.Name));
    }

    [Fact]
    public void Files_network_and_threads_are_allowed()
    {
        var compilation = compiler.Compile("""
            public sealed class Free : Strategy
            {
                private readonly HttpClient _http = new();
                private Task<string>? _answer;

                protected override void OnStarted()
                {
                    File.Exists("levels.csv");
                    new Thread(() => { }).Start();
                    _answer = Task.Run(() => _http.GetStringAsync("http://localhost/"));
                }
            }
            """);

        Assert.Empty(compilation.Problems);
        compilation.Strategies!.Dispose();
    }

    [Fact]
    public void Two_files_cannot_have_the_same_path()
        => Assert.Throws<ArgumentException>(() => compiler.Compile(new StrategySource("A.cs", ""), new StrategySource("a.cs", "")));

    private static string GuidePath()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder!.FullName, "Njord.slnx")))
        {
            folder = folder.Parent;
        }

        return Path.Combine(folder.FullName, "docs", "07-strategies.md");
    }

    #endregion

    #region Problems of the code

    [Fact]
    public void Errors_tell_the_file_and_the_line_in_order()
    {
        var compilation = compiler.Compile(
            new StrategySource("B.cs", "public sealed class B : Strategy\n{\n    private int _count = Unknown;\n}\n"),
            new StrategySource("A.cs", "public sealed class A : Strategy\n{\n    private int _count = 1\n}\n"));

        Assert.Null(compilation.Strategies);
        Assert.Equal(["A.cs", "B.cs"], compilation.Problems.Where(IsError).Select(problem => problem.Path));
        Assert.Equal("A.cs(3,27): error CS1002: ; expected", compilation.Problems.First(IsError).ToString());
        Assert.Equal((3, 26, "CS0103"), Place(compilation.Problems.Last(IsError)));
    }

    [Fact]
    public void Warning_does_not_prevent_from_running()
    {
        var compilation = compiler.Compile("public sealed class A : Strategy\n{\n    private int _unused;\n}\n");

        var warning = Assert.Single(compilation.Problems);
        Assert.Equal((CodeProblemSeverity.Warning, 3), (warning.Severity, warning.Line));
        Assert.NotNull(compilation.Strategies);
        compilation.Strategies.Dispose();
    }

    [Theory]
    [InlineData("DateTime.Now")]
    [InlineData("System.DateTime.UtcNow")]
    [InlineData("DateTime.Today")]
    [InlineData("DateTimeOffset.Now")]
    [InlineData("DateTimeOffset.UtcNow")]
    [InlineData("TimeProvider.System")]
    [InlineData("Today")]
    [InlineData("Hidden.UtcNow")]
    public void Clock_of_the_system_is_forbidden_however_it_is_written(string reading)
    {
        var compilation = compiler.Compile($$"""
            using static System.DateTime;
            using Hidden = System.DateTime;
            public sealed class A : Strategy
            {
                private readonly Func<object> _read = () => {{reading}};
                protected override void OnStarted() => _read();
            }
            """);

        Assert.Null(compilation.Strategies);
        var problem = Assert.Single(compilation.Problems, IsError);
        Assert.Equal((CodeProblemCodes.SystemClock, 5), (problem.Code, problem.Line));
    }

    [Fact]
    public void Clock_of_the_strategy_and_other_names_alike_are_allowed()
    {
        var compilation = compiler.Compile("""
            public sealed class A : Strategy
            {
                private static string Today => "monday";
                private readonly DateTime _start = new(2026, 12, 23);

                protected override void OnStarted() => Log($"{Today} {Clock.Now} {_start}");
            }
            """);

        Assert.Empty(compilation.Problems);
        compilation.Strategies!.Dispose();
    }

    [Fact]
    public void Rest_of_njord_cannot_be_reached()
    {
        // The compiler itself is loaded in this process, and strategies still cannot name it.
        var compilation = compiler.Compile("public sealed class A : Strategy\n{\n    private Njord.Scripting.ImplicitUsings? _x;\n}\n");

        Assert.Contains(compilation.Problems, problem => problem.Code == "CS0234");
    }

    #endregion

    #region Problems of the strategies

    [Fact]
    public void Wrong_strategy_is_told_where_it_is_declared()
    {
        var compilation = compiler.Compile("""

            public sealed class A : Strategy
            {
                public A() => throw new InvalidOperationException("no luck");
            }
            public sealed class B : Strategy
            {
                [Parameter]
                public DateTime Start { get; init; }
            }
            """);

        Assert.Null(compilation.Strategies);
        Assert.Equal(
            [
                "Test.cs(2,21): error NJ0002: A cannot be created: no luck",
                "Test.cs(6,21): error NJ0002: The parameter Start cannot be of the type DateTime.",
            ],
            compilation.Problems.Select(problem => problem.ToString()));
    }

    [Fact]
    public void Files_without_strategy_are_refused()
    {
        var problem = Assert.Single(compiler.Compile("public abstract class A : Strategy;").Problems);

        Assert.Equal((CodeProblemCodes.NoStrategy, ""), (problem.Code, problem.Path));
        Assert.StartsWith("error NJ0003: ", problem.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Two_strategies_cannot_have_the_same_name()
    {
        var compilation = compiler.Compile("namespace X { public sealed class A : Strategy; }\nnamespace Y { public sealed class A : Strategy; }");

        Assert.Null(compilation.Strategies);
        Assert.Equal([(1, 35, CodeProblemCodes.SameName), (2, 35, CodeProblemCodes.SameName)], compilation.Problems.Select(Place));
    }

    #endregion

    private static bool IsError(CodeProblem problem)
        => problem.Severity == CodeProblemSeverity.Error;

    private static (int Line, int Column, string Code) Place(CodeProblem problem)
        => (problem.Line, problem.Column, problem.Code);
}
