using System.Text;

namespace Njord.Serialization.Generators;

/// <summary>64-bit FNV-1a hash of a text, stable across runs and platforms.</summary>
internal static class Fingerprint
{
    private const ulong OffsetBasis = 14695981039346656037;
    private const ulong Prime = 1099511628211;

    public static ulong Of(string text)
    {
        var hash = OffsetBasis;
        foreach (var value in Encoding.UTF8.GetBytes(text))
        {
            hash ^= value;
            hash *= Prime;
        }

        return hash;
    }
}
