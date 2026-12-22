using System.Text.Json;

namespace Njord.Connector.Massive.Reference;

/// <summary>A split of <c>stocks/v1/splits</c>.</summary>
/// <param name="ExecutionDate">The first day traded after the split.</param>
/// <param name="AdjustmentType"><c>forward_split</c>, <c>reverse_split</c> or <c>stock_dividend</c>; null if not told.</param>
/// <param name="SplitFrom">Shares before.</param>
/// <param name="SplitTo">Shares after.</param>
internal sealed record MassiveSplit(DateOnly ExecutionDate, string? AdjustmentType, decimal SplitFrom, decimal SplitTo)
{
    public static MassiveSplit Read(JsonElement item)
    {
        var day = MassiveReferenceJson.Day(item, "execution_date") ?? throw new InvalidDataException("A split of Massive has no 'execution_date'.");
        return new MassiveSplit(
            day,
            MassiveReferenceJson.Text(item, "adjustment_type"),
            MassiveReferenceJson.RequiredNumber(item, "split_from"),
            MassiveReferenceJson.RequiredNumber(item, "split_to"));
    }
}
