namespace Njord.Serialization;

/// <summary>
/// Registers a converter for the messages of this assembly: every member of the converted type is then written by
/// the converter instead of being decomposed.
/// </summary>
/// <param name="converterType">A type implementing <see cref="IBusConverter{T}"/> for exactly one type.</param>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class BusConverterAttribute(Type converterType) : Attribute
{
    /// <summary>The converter type.</summary>
    public Type ConverterType { get; } = converterType;
}
