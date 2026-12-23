using System.Globalization;
using Njord.Domain.Instruments;
using Njord.Domain.Numerics;

namespace Njord.Strategies.Parameters;

/// <summary>How the values of one type of parameter are written: always the same text for the same value, in every culture.</summary>
/// <param name="Expected">What a text must be, for the user, e.g. <c>a whole number</c>.</param>
/// <param name="Read">Reads a text; null when it is not a value.</param>
/// <param name="Write">Writes a value.</param>
/// <param name="ToNumber">The value to compare with the bounds; null when the type is not a number.</param>
internal sealed record ParameterFormat(
    string Expected, Func<string, object?> Read, Func<object, string> Write, Func<object, double>? ToNumber)
{
    private const NumberStyles Whole = NumberStyles.AllowLeadingSign;
    private const NumberStyles Decimal = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;
    private const NumberStyles Floating = Decimal | NumberStyles.AllowExponent;

    private static readonly CultureInfo _culture = CultureInfo.InvariantCulture;

    private static readonly Dictionary<Type, ParameterFormat> _formats = new()
    {
        [typeof(int)] = new("a whole number", text => int.TryParse(text, Whole, _culture, out var value) ? value : null, WriteInvariant, value => (int)value),
        [typeof(long)] = new("a whole number", text => long.TryParse(text, Whole, _culture, out var value) ? value : null, WriteInvariant, value => (long)value),
        [typeof(double)] = new("a number", text => ReadDouble(text), WriteInvariant, value => (double)value),
        [typeof(decimal)] = new("a number", text => decimal.TryParse(text, Decimal, _culture, out var value) ? value : null, WriteDecimal, value => (double)(decimal)value),
        [typeof(bool)] = new("true or false", text => bool.TryParse(text, out var value) ? value : null, value => (bool)value ? "true" : "false", null),
        [typeof(string)] = new("a text", text => text, value => (string)value, null),
        [typeof(TimeSpan)] = new("a duration such as 00:30:00", text => TimeSpan.TryParseExact(text, "c", _culture, out var value) ? value : null, WriteInvariant, null),
        [typeof(Price)] = new("a price", text => Price.TryParse(text, out var value) ? value : null, value => value.ToString()!, value => ((Price)value).ToDouble()),
        [typeof(Quantity)] = new("a quantity", text => Quantity.TryParse(text, out var value) ? value : null, value => value.ToString()!, value => ((Quantity)value).ToDouble()),
        [typeof(NjordSymbol)] = new("a Njord symbol such as EQ:AAPL.US", text => NjordSymbol.TryParse(text, out var value) ? value : null, value => value.ToString()!, null),
    };

    /// <summary>The format of <paramref name="type"/>; null when it cannot be a parameter.</summary>
    public static ParameterFormat? Of(Type type)
    {
        if (!type.IsEnum)
        {
            return _formats.GetValueOrDefault(type);
        }

        var names = string.Join(", ", Enum.GetNames(type));
        return new ParameterFormat($"one of {names}", text => ReadName(type, text), value => value.ToString()!, null);
    }

    private static double? ReadDouble(string text)
        => double.TryParse(text, Floating, _culture, out var value) && double.IsFinite(value) ? value : null;

    /// <summary>Reads a name of an enumeration, whatever its case; never its number.</summary>
    private static object? ReadName(Type type, string text)
    {
        var name = Enum.GetNames(type).FirstOrDefault(name => string.Equals(name, text, StringComparison.OrdinalIgnoreCase));
        return name is null ? null : Enum.Parse(type, name);
    }

    private static string WriteInvariant(object value)
        => ((IFormattable)value).ToString(null, _culture);

    /// <summary>Without trailing zeros: 0.50 and 0.5 are the same value.</summary>
    private static string WriteDecimal(object value)
        => ((decimal)value).ToString("0.############################", _culture);
}
