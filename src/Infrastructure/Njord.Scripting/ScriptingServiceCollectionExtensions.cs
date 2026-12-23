using Microsoft.Extensions.DependencyInjection;
using Njord.Strategies.Compilation;

namespace Njord.Scripting;

/// <summary>Registers the compilation of the strategies.</summary>
public static class ScriptingServiceCollectionExtensions
{
    /// <summary>Registers the <see cref="IStrategyCompiler"/>; nothing is read before the first compilation.</summary>
    public static IServiceCollection AddStrategyCompiler(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddSingleton<IStrategyCompiler, RoslynStrategyCompiler>();
        return services;
    }
}
