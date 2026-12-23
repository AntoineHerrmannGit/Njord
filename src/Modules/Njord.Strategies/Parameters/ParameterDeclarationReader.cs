using System.Reflection;
using System.Runtime.CompilerServices;

namespace Njord.Strategies.Parameters;

/// <summary>Reads the parameters declared by the class of a strategy, and finds the mistakes of its author.</summary>
/// <param name="sample">A strategy of this class just created: its properties hold their default values.</param>
internal sealed class ParameterDeclarationReader(Strategy sample)
{
    private readonly List<string> _problems = [];

    /// <summary>What the author must correct.</summary>
    public IReadOnlyList<string> Problems
        => _problems;

    /// <summary>Reads every parameter, those of the base classes included.</summary>
    public IReadOnlyList<StrategyParameter> Read()
    {
        var parameters = new List<StrategyParameter>();
        var properties = sample.GetType().GetProperties(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        foreach (var property in properties)
        {
            var declaration = property.GetCustomAttribute<ParameterAttribute>();
            var isRequired = property.IsDefined(typeof(RequiredMemberAttribute));
            if (declaration is null)
            {
                if (isRequired)
                {
                    _problems.Add($"{property.Name} is required but is not a parameter: nothing would set it.");
                }

                continue;
            }

            var parameter = TryRead(property, declaration, isRequired);
            if (parameter is not null)
            {
                parameters.Add(parameter);
            }
        }

        foreach (var name in parameters.GroupBy(parameter => parameter.Name).Where(group => group.Count() > 1).Select(group => group.Key))
        {
            _problems.Add($"Two parameters are called {name}.");
        }

        return parameters;
    }

    private StrategyParameter? TryRead(PropertyInfo property, ParameterAttribute declaration, bool isRequired)
    {
        var getter = property.GetGetMethod(nonPublic: false);
        var setter = property.GetSetMethod(nonPublic: false);
        if (getter is null || setter is null || getter.IsStatic)
        {
            _problems.Add($"The parameter {property.Name} must be a public property with {{ get; init; }}.");
            return null;
        }

        var format = ParameterFormat.Of(property.PropertyType);
        if (format is null)
        {
            _problems.Add($"The parameter {property.Name} cannot be of the type {property.PropertyType.Name}.");
            return null;
        }

        var hasBounds = !double.IsNegativeInfinity(declaration.Minimum) || !double.IsPositiveInfinity(declaration.Maximum);
        if (hasBounds && format.ToNumber is null)
        {
            _problems.Add($"The parameter {property.Name} is not a number: it cannot have bounds.");
            return null;
        }

        // Written so that a bound that is not a number is refused too.
        if (!(declaration.Minimum <= declaration.Maximum))
        {
            _problems.Add($"The parameter {property.Name} has a minimum above its maximum.");
            return null;
        }

        var value = property.GetValue(sample);
        var parameter = new StrategyParameter(property, format, declaration, isRequired, value);
        var defaultProblem = isRequired || value is null ? null : parameter.FindBoundProblem(value);
        if (defaultProblem is not null)
        {
            _problems.Add($"The default value is wrong: {defaultProblem}");
            return null;
        }

        return parameter;
    }
}
