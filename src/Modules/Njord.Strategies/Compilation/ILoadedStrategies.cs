using Njord.Strategies.Parameters;

namespace Njord.Strategies.Compilation;

/// <summary>
/// Strategies compiled together and loaded in memory. Several versions can be loaded at the same time: a session goes on
/// with the one it started with.
/// </summary>
/// <remarks>
/// Once disposed, the memory is given back when nothing uses these strategies any more: the sessions that run are not
/// disturbed.
/// </remarks>
public interface ILoadedStrategies : IDisposable
{
    /// <summary>The strategies found, sorted by name.</summary>
    /// <exception cref="ObjectDisposedException">They were disposed.</exception>
    IReadOnlyList<StrategyDefinition> Definitions { get; }
}
