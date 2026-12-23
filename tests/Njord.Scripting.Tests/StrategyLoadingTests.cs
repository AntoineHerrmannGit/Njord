using System.Diagnostics;
using System.Runtime.CompilerServices;
using Njord.Strategies;
using Njord.Strategies.Compilation;

namespace Njord.Scripting.Tests;

public sealed class StrategyLoadingTests(CompilerFixture compiler) : IClassFixture<CompilerFixture>
{
    private static readonly Dictionary<string, string> _defaults = [];

    [Fact]
    public void Two_versions_live_side_by_side()
    {
        using var before = compiler.Compile(Named("first")).Strategies!;
        using var after = compiler.Compile(Named("second")).Strategies!;

        Assert.Equal(("first", "second"), (Create(before).ToString(), Create(after).ToString()));
    }

    [Fact]
    public void Strategy_goes_on_after_its_version_is_disposed()
    {
        var loaded = compiler.Compile(Named("still here")).Strategies!;
        var strategy = Create(loaded);

        loaded.Dispose();
        loaded.Dispose();
        GC.Collect();

        Assert.Equal("still here", strategy.ToString());
        Assert.Throws<ObjectDisposedException>(() => loaded.Definitions);
    }

    [Fact]
    public void Memory_is_given_back_once_nothing_uses_the_version()
    {
        var type = LoadAndForget();

        // The collection happens in several steps: a bounded number of tries.
        for (var attempt = 0; attempt < 20 && type.IsAlive; attempt++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        Assert.False(type.IsAlive);
    }

    [Fact]
    public void Failure_of_a_strategy_tells_its_file_and_its_line()
    {
        using var loaded = compiler.Compile("""
            public sealed class A : Strategy
            {
                public override string ToString()
                    => throw new InvalidOperationException();
            }
            """).Strategies!;
        var strategy = Create(loaded);

        var failure = Assert.Throws<InvalidOperationException>(() => strategy.ToString());

        var place = new StackTrace(failure, fNeedFileInfo: true).GetFrame(0)!;
        Assert.Equal(("Test.cs", 4), (place.GetFileName(), place.GetFileLineNumber()));
    }

    /// <summary>Apart, so that no local variable of the test keeps the version.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private WeakReference LoadAndForget()
    {
        using var loaded = compiler.Compile(Named("gone")).Strategies!;
        return new WeakReference(Create(loaded).GetType());
    }

    private static Strategy Create(ILoadedStrategies loaded)
        => loaded.Definitions[0].TryCreate(_defaults, out _)!;

    private static string Named(string name)
        => $$"""
            public sealed class A : Strategy
            {
                public override string ToString() => "{{name}}";
            }
            """;
}
