using System.Runtime.CompilerServices;
using Njord.Domain.Instruments;

namespace Njord.Domain;

/// <summary>
/// Argument checks for constructors of business types, outside the hot path. Each method returns the value when valid,
/// so it can be assigned in one statement, and throws an <see cref="ArgumentException"/> naming the argument otherwise.
/// </summary>
internal static class Guard
{
    /// <summary>A declared enum value other than the zero value, which means "not set".</summary>
    public static T Defined<T>(T value, [CallerArgumentExpression(nameof(value))] string paramName = "")
        where T : struct, Enum
        => !EqualityComparer<T>.Default.Equals(value, default) && Enum.IsDefined(value)
            ? value
            : throw new ArgumentException($"'{value}' is not a valid {typeof(T).Name}.", paramName);

    /// <summary>A non-null reference.</summary>
    public static T NotNull<T>(T? value, [CallerArgumentExpression(nameof(value))] string paramName = "")
        where T : class
        => value ?? throw new ArgumentNullException(paramName);

    /// <summary>A text with at least one non-white-space character.</summary>
    public static string NotBlank(string value, [CallerArgumentExpression(nameof(value))] string paramName = "")
        => !string.IsNullOrWhiteSpace(value) ? value : throw new ArgumentException("A value is required.", paramName);

    /// <summary>A code: non-empty, without white space.</summary>
    public static string Code(string value, [CallerArgumentExpression(nameof(value))] string paramName = "")
        => !string.IsNullOrEmpty(value) && !value.Any(char.IsWhiteSpace)
            ? value
            : throw new ArgumentException($"'{value}' is not a code (non-empty, no white space).", paramName);

    /// <summary>An instrument identifier allocated by the reference data.</summary>
    public static InstrumentId Assigned(InstrumentId value, [CallerArgumentExpression(nameof(value))] string paramName = "")
        => value.IsAssigned ? value : throw new ArgumentException("An assigned instrument is required.", paramName);

    /// <summary>A number of days or units, zero or more.</summary>
    public static int NonNegative(int value, [CallerArgumentExpression(nameof(value))] string paramName = "")
        => value >= 0 ? value : throw new ArgumentOutOfRangeException(paramName, value, "The value cannot be negative.");

    /// <summary>A strictly positive amount.</summary>
    public static decimal Positive(decimal value, [CallerArgumentExpression(nameof(value))] string paramName = "")
        => value > 0 ? value : throw new ArgumentOutOfRangeException(paramName, value, "The value must be strictly positive.");
}
