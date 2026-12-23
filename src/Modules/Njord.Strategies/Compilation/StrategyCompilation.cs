namespace Njord.Strategies.Compilation;

/// <summary>What a compilation gives.</summary>
/// <param name="Strategies">The strategies, to dispose once replaced; null when an error prevents them from running.</param>
/// <param name="Problems">Everything found, errors and warnings, in the order of the files and of the lines.</param>
public sealed record StrategyCompilation(ILoadedStrategies? Strategies, IReadOnlyList<CodeProblem> Problems);
