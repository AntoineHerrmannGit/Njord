namespace Njord.Serialization.Generators;

/// <summary>A type written directly by a <c>BusWriter</c> method, e.g. <c>WriteInt64</c>.</summary>
internal sealed class PrimitiveType
{
    public PrimitiveType(string methodSuffix, int size, string sizeConstant)
    {
        MethodSuffix = methodSuffix;
        Size = size;
        SizeConstant = sizeConstant;
    }

    /// <summary>Suffix of the <c>BusWriter.Write…</c> and <c>BusReader.Read…</c> methods.</summary>
    public string MethodSuffix { get; }

    /// <summary>Size in bytes.</summary>
    public int Size { get; }

    /// <summary>Name of the <c>BusSize</c> constant holding the size.</summary>
    public string SizeConstant { get; }
}
