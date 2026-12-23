using System.Reflection;

namespace Njord.Strategies.Parameters;

/// <summary>A class of strategy and its parameters: checks the class once, then creates a new strategy for each session.</summary>
public sealed class StrategyDefinition
{
    private readonly ConstructorInfo _constructor;

    private StrategyDefinition(string name, ConstructorInfo constructor, IReadOnlyList<StrategyParameter> parameters)
    {
        Name = name;
        _constructor = constructor;
        Parameters = parameters;
    }

    /// <summary>The name of the class.</summary>
    public string Name { get; }

    /// <summary>Its parameters, in the order they are declared.</summary>
    public IReadOnlyList<StrategyParameter> Parameters { get; }

    /// <summary>Reads the class <paramref name="type"/>; returns null and everything its author must correct otherwise.</summary>
    public static StrategyDefinition? TryRead(Type type, out IReadOnlyList<string> problems)
    {
        ArgumentNullException.ThrowIfNull(type);
        if (!typeof(Strategy).IsAssignableFrom(type) || type.IsAbstract || type.ContainsGenericParameters)
        {
            problems = [$"{type.Name} is not a class that derives from {nameof(Strategy)} and can be created."];
            return null;
        }

        var constructor = type.GetConstructor(Type.EmptyTypes);
        if (constructor is null)
        {
            problems = [$"{type.Name} needs a public constructor without argument: its settings are parameters."];
            return null;
        }

        var sample = TryConstruct(type.Name, constructor, out var failure);
        if (sample is null)
        {
            problems = [failure!];
            return null;
        }

        var reader = new ParameterDeclarationReader(sample);
        var parameters = reader.Read();
        problems = reader.Problems;
        return problems.Count == 0 ? new StrategyDefinition(type.Name, constructor, parameters) : null;
    }

    /// <summary>
    /// Creates a strategy with <paramref name="values"/>, by name of parameter, and the defaults for the others; returns
    /// null and everything that is wrong for its user otherwise.
    /// </summary>
    public Strategy? TryCreate(IReadOnlyDictionary<string, string> values, out IReadOnlyList<string> problems)
    {
        ArgumentNullException.ThrowIfNull(values);
        var strategy = TryConstruct(Name, _constructor, out var failure);
        if (strategy is null)
        {
            problems = [failure!];
            return null;
        }

        var found = FindUnknownNames(values);
        foreach (var parameter in Parameters)
        {
            var problem = TrySet(strategy, parameter, values);
            if (problem is not null)
            {
                found.Add(problem);
            }
        }

        if (found.Count == 0)
        {
            found.AddRange(strategy.CheckParameters());
        }

        problems = found;
        return found.Count == 0 ? strategy : null;
    }

    private List<string> FindUnknownNames(IReadOnlyDictionary<string, string> values)
    {
        var known = Parameters.Select(parameter => parameter.Name).ToList();
        var list = known.Count == 0 ? "none" : string.Join(", ", known);
        return values.Keys.Except(known).Select(name => $"{Name} has no parameter {name}; it has: {list}.").ToList();
    }

    private static string? TrySet(Strategy strategy, StrategyParameter parameter, IReadOnlyDictionary<string, string> values)
    {
        if (!values.TryGetValue(parameter.Name, out var text))
        {
            return parameter.IsRequired ? $"{parameter.Name} must be given." : null;
        }

        var value = parameter.TryRead(text, out var problem);
        if (value is null)
        {
            return problem;
        }

        try
        {
            parameter.Set(strategy, value);
            return null;
        }
        catch (TargetInvocationException exception)
        {
            return $"{parameter.Name} cannot be '{text}': {exception.InnerException?.Message}";
        }
    }

    /// <summary>Creates the strategy with its defaults; what its constructor throws is told as a problem.</summary>
    private static Strategy? TryConstruct(string name, ConstructorInfo constructor, out string? failure)
    {
        failure = null;
        try
        {
            return (Strategy)constructor.Invoke([]);
        }
        catch (TargetInvocationException exception)
        {
            failure = $"{name} cannot be created: {exception.InnerException?.Message}";
            return null;
        }
    }
}
