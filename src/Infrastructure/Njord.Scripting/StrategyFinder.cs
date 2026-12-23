using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Njord.Strategies;
using Njord.Strategies.Compilation;
using Njord.Strategies.Parameters;

namespace Njord.Scripting;

/// <summary>Finds the classes of strategy of a compilation, and what their author must correct.</summary>
internal sealed class StrategyFinder(CSharpCompilation compilation)
{
    private readonly List<CodeProblem> _problems = [];

    public IReadOnlyList<CodeProblem> Problems
        => _problems;

    /// <summary>Reads the strategies of <paramref name="assembly"/>; an abstract class only serves the others.</summary>
    public IReadOnlyList<StrategyDefinition> Find(Assembly assembly)
    {
        var types = assembly.GetTypes().Where(type => type.IsSubclassOf(typeof(Strategy)) && !type.IsAbstract).ToList();
        if (types.Count == 0)
        {
            _problems.Add(CodeProblems.At(null, CodeProblemCodes.NoStrategy, $"There is no strategy: no class derives from {nameof(Strategy)} or {nameof(ComposedStrategy)}."));
        }

        foreach (var type in types.GroupBy(type => type.Name).Where(group => group.Count() > 1).SelectMany(group => group))
        {
            _problems.Add(CodeProblems.At(PlaceOf(type), CodeProblemCodes.SameName, $"Two strategies are called {type.Name}."));
        }

        var definitions = new List<StrategyDefinition>();
        foreach (var type in types)
        {
            var definition = StrategyDefinition.TryRead(type, out var problems);
            _problems.AddRange(problems.Select(problem => CodeProblems.At(PlaceOf(type), CodeProblemCodes.WrongStrategy, problem)));
            if (definition is not null)
            {
                definitions.Add(definition);
            }
        }

        return definitions.OrderBy(definition => definition.Name, StringComparer.Ordinal).ToList();
    }

    /// <summary>Where the class is declared.</summary>
    private Location? PlaceOf(Type type)
        => compilation.GetTypeByMetadataName(type.FullName!)?.Locations.FirstOrDefault();
}
