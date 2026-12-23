namespace Njord.Strategies.Compilation;

/// <summary>Turns the C# files of strategies into strategies that can be created, without restarting (STRAT-01).</summary>
public interface IStrategyCompiler
{
    /// <summary>
    /// Compiles <paramref name="sources"/> together and loads the result. It takes a while: not to be called on the
    /// thread of the user interface, nor on that of the market data.
    /// </summary>
    /// <remarks>Each class of strategy is created once, to read its parameters: its constructor runs.</remarks>
    /// <param name="name">The name of the whole, for the tools that show what is loaded.</param>
    /// <param name="sources">The files; each has its own path.</param>
    /// <param name="cancellationToken">Gives up, for example because the text changed again.</param>
    /// <exception cref="ArgumentException">Two files have the same path.</exception>
    StrategyCompilation Compile(string name, IReadOnlyList<StrategySource> sources, CancellationToken cancellationToken);
}
