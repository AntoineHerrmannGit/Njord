using Microsoft.Extensions.DependencyInjection;
using Njord.Strategies.Compilation;

namespace Njord.Scripting.Tests;

/// <summary>One compiler for every test: finding the assemblies of .NET takes a while.</summary>
public sealed class CompilerFixture : IDisposable
{
    private readonly ServiceProvider _services = new ServiceCollection().AddStrategyCompiler().BuildServiceProvider();

    public StrategyCompilation Compile(params StrategySource[] sources)
        => _services.GetRequiredService<IStrategyCompiler>().Compile("Test", sources, CancellationToken.None);

    /// <summary>Compiles one file, <c>Test.cs</c>.</summary>
    public StrategyCompilation Compile(string text)
        => Compile(new StrategySource("Test.cs", text));

    public void Dispose()
        => _services.Dispose();
}
