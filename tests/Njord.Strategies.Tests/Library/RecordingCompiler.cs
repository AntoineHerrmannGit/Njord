using Njord.Strategies.Compilation;

namespace Njord.Strategies.Tests.Library;

/// <summary>Compiles nothing, and keeps what it was asked.</summary>
internal sealed class RecordingCompiler : IStrategyCompiler
{
    public string? Name { get; private set; }

    public IReadOnlyList<StrategySource> Sources { get; private set; } = [];

    public StrategyCompilation Compile(string name, IReadOnlyList<StrategySource> sources, CancellationToken cancellationToken)
    {
        Name = name;
        Sources = sources;
        return new StrategyCompilation(null, []);
    }
}
