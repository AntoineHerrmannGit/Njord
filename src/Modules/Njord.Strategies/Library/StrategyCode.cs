using Njord.Strategies.Compilation;

namespace Njord.Strategies.Library;

/// <summary>The code of a strategy as it was when read: later changes of the files do not touch it.</summary>
/// <param name="Name">The name of its folder.</param>
/// <param name="Version">The version of these files.</param>
/// <param name="Sources">Its C# files and the shared ones, in the order of their paths.</param>
public sealed record StrategyCode(string Name, StrategyVersion Version, IReadOnlyList<StrategySource> Sources);
