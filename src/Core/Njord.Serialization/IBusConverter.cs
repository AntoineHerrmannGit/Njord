namespace Njord.Serialization;

/// <summary>
/// Extension point for a type the generator cannot decompose (no public constructor matching its properties, or a
/// more compact encoding wanted). Registered for an assembly with <see cref="BusConverterAttribute"/>.
/// </summary>
/// <typeparam name="T">The converted type.</typeparam>
public interface IBusConverter<T>
{
    /// <summary>Exact number of bytes <see cref="Write"/> produces for <paramref name="value"/>.</summary>
    static abstract int GetSerializedSize(T value);

    /// <summary>Writes <paramref name="value"/>.</summary>
    static abstract void Write(ref BusWriter writer, T value);

    /// <summary>Reads a value written by <see cref="Write"/>.</summary>
    /// <exception cref="InvalidDataException">The bytes are truncated or malformed.</exception>
    static abstract T Read(ref BusReader reader);
}
