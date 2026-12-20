namespace Njord.Serialization.Generators;

/// <summary>Full metadata names of the serialization types the generator looks for or emits.</summary>
internal static class KnownNames
{
    public const string BusMessageAttribute = "Njord.Serialization.BusMessageAttribute";

    public const string BusConverterAttribute = "Njord.Serialization.BusConverterAttribute";

    public const string BusConverterInterface = "Njord.Serialization.IBusConverter`1";

    public const string ReadOnlyListInterface = "System.Collections.Generic.IReadOnlyList`1";

    public const string Namespace = "global::Njord.Serialization";
}
