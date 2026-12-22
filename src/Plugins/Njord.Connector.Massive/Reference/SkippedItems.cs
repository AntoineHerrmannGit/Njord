namespace Njord.Connector.Massive.Reference;

/// <summary>The items of an answer left out of an import, told to the user in a few lines.</summary>
internal sealed class SkippedItems
{
    private const int ShownItems = 5;

    private readonly List<string> _reasons = [];

    public void Add(string reason)
        => _reasons.Add(reason);

    /// <summary>The first reasons, then how many more there are.</summary>
    public IReadOnlyList<string> ToWarnings()
    {
        var warnings = _reasons.Take(ShownItems).ToList();
        if (_reasons.Count > ShownItems)
        {
            warnings.Add($"… and {_reasons.Count - ShownItems} more left out.");
        }

        return warnings;
    }
}
