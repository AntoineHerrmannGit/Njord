using System.Globalization;
using System.Reflection;

namespace Njord.Strategies.Parameters;

/// <summary>A parameter of a strategy, as declared by <see cref="ParameterAttribute"/>.</summary>
public sealed class StrategyParameter
{
    private readonly PropertyInfo _property;
    private readonly ParameterFormat _format;

    internal StrategyParameter(PropertyInfo property, ParameterFormat format, ParameterAttribute declaration, bool isRequired, object? defaultValue)
    {
        _property = property;
        _format = format;
        Name = NameOf(property);
        Description = declaration.Description;
        Minimum = declaration.Minimum;
        Maximum = declaration.Maximum;
        IsRequired = isRequired;
        Default = isRequired || defaultValue is null ? null : format.Write(defaultValue);
    }

    /// <summary>Its name in a request: that of the property, starting in lower case.</summary>
    public string Name { get; }

    /// <summary>The type of its values.</summary>
    public Type Type
        => _property.PropertyType;

    /// <summary>What it changes; null when the author did not say.</summary>
    public string? Description { get; }

    /// <summary>True when it has no default, and must be given.</summary>
    public bool IsRequired { get; }

    /// <summary>The text of its default value; null when there is none.</summary>
    public string? Default { get; }

    /// <summary>The smallest value allowed; negative infinity when there is no bound.</summary>
    public double Minimum { get; }

    /// <summary>The largest value allowed; positive infinity when there is no bound.</summary>
    public double Maximum { get; }

    internal static string NameOf(PropertyInfo property)
        => char.ToLowerInvariant(property.Name[0]) + property.Name[1..];

    /// <summary>Reads <paramref name="text"/>; returns null and why when it is not a value allowed.</summary>
    internal object? TryRead(string text, out string? problem)
    {
        var value = _format.Read(text);
        if (value is null)
        {
            problem = $"{Name} must be {_format.Expected}, not '{text}'.";
            return null;
        }

        problem = FindBoundProblem(value);
        return problem is null ? value : null;
    }

    /// <summary>Tells how <paramref name="value"/> is out of the bounds; null when it is within.</summary>
    internal string? FindBoundProblem(object value)
    {
        if (_format.ToNumber is null)
        {
            return null;
        }

        var number = _format.ToNumber(value);
        if (number < Minimum)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{Name} must be at least {Minimum}, not {_format.Write(value)}.");
        }

        if (number > Maximum)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{Name} must be at most {Maximum}, not {_format.Write(value)}.");
        }

        return null;
    }

    internal void Set(Strategy strategy, object value)
        => _property.SetValue(strategy, value);
}
