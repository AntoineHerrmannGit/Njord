using System.Reflection;
using System.Runtime.Loader;

namespace Njord.Scripting;

/// <summary>
/// Holds one compilation, so that it can leave the memory. Everything else is that of the process: a strategy derives
/// from the very class the process knows.
/// </summary>
internal sealed class StrategyLoadContext(string name) : AssemblyLoadContext($"strategies:{name}", isCollectible: true)
{
    protected override Assembly? Load(AssemblyName assemblyName)
        => null;
}
