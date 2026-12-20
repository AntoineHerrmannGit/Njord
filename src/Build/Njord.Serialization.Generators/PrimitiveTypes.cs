
namespace Njord.Serialization.Generators;

/// <summary>Types written directly by <c>BusWriter</c>, by full metadata name.</summary>
internal static class PrimitiveTypes
{
    private static readonly Dictionary<string, PrimitiveType> _byName = new()
    {
        ["System.Boolean"] = new PrimitiveType("Boolean", 1, "OneByte"),
        ["System.Byte"] = new PrimitiveType("Byte", 1, "OneByte"),
        ["System.SByte"] = new PrimitiveType("SByte", 1, "OneByte"),
        ["System.Int16"] = new PrimitiveType("Int16", 2, "TwoBytes"),
        ["System.UInt16"] = new PrimitiveType("UInt16", 2, "TwoBytes"),
        ["System.Char"] = new PrimitiveType("Char", 2, "TwoBytes"),
        ["System.Int32"] = new PrimitiveType("Int32", 4, "FourBytes"),
        ["System.UInt32"] = new PrimitiveType("UInt32", 4, "FourBytes"),
        ["System.Single"] = new PrimitiveType("Single", 4, "FourBytes"),
        ["System.Int64"] = new PrimitiveType("Int64", 8, "EightBytes"),
        ["System.UInt64"] = new PrimitiveType("UInt64", 8, "EightBytes"),
        ["System.Double"] = new PrimitiveType("Double", 8, "EightBytes"),
        ["System.Decimal"] = new PrimitiveType("Decimal", 16, "SixteenBytes"),
        ["System.Guid"] = new PrimitiveType("Guid", 16, "SixteenBytes"),
        ["System.Int128"] = new PrimitiveType("Int128", 16, "SixteenBytes"),
        ["System.UInt128"] = new PrimitiveType("UInt128", 16, "SixteenBytes"),
        ["System.DateOnly"] = new PrimitiveType("Date", 4, "FourBytes"),
        ["System.TimeOnly"] = new PrimitiveType("Time", 8, "EightBytes"),
        ["System.TimeSpan"] = new PrimitiveType("TimeSpan", 8, "EightBytes"),
    };

    /// <summary>The primitive with this full metadata name, or null.</summary>
    public static PrimitiveType? Find(string fullMetadataName)
    {
        if (_byName.TryGetValue(fullMetadataName, out var primitive))
        {
            return primitive;
        }

        return null;
    }
}
