namespace Njord.Connector.Massive.Reference;

/// <summary>
/// The index each index option root is written on, where the root is not the code of the index itself: the weekly
/// options settled at the close, such as <c>SPXW</c> on <c>SPX</c>.
/// </summary>
internal static class MassiveIndexOptionRoots
{
    private static readonly Dictionary<string, string> _indexOfRoot = new(StringComparer.Ordinal)
    {
        ["SPXW"] = "SPX",
        ["NDXP"] = "NDX",
        ["RUTW"] = "RUT",
        ["VIXW"] = "VIX",
    };

    /// <summary>The code of the index the options of <paramref name="root"/> are written on, such as <c>SPX</c> for <c>SPXW</c>.</summary>
    public static string IndexOf(string root)
        => _indexOfRoot.GetValueOrDefault(root, root);
}
