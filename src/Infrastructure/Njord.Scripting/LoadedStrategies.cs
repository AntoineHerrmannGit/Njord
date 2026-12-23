using Njord.Strategies.Compilation;
using Njord.Strategies.Parameters;

namespace Njord.Scripting;

/// <summary>The strategies of one compilation, and the context that holds them.</summary>
internal sealed class LoadedStrategies(StrategyLoadContext context, IReadOnlyList<StrategyDefinition> definitions) : ILoadedStrategies
{
    /// <summary>Null once disposed: a definition held here would keep the context in memory.</summary>
    private IReadOnlyList<StrategyDefinition>? _definitions = definitions;

    public IReadOnlyList<StrategyDefinition> Definitions
        => _definitions ?? throw new ObjectDisposedException(nameof(LoadedStrategies));

    public void Dispose()
    {
        if (_definitions is null)
        {
            return;
        }

        _definitions = null;
        context.Unload();
    }
}
