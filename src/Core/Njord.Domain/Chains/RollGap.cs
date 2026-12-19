using System.Globalization;

namespace Njord.Domain.Chains;

/// <summary>The price gap between two contracts at a roll, as a difference and as a ratio.</summary>
/// <param name="RollDate">First trading day the new contract is held.</param>
/// <param name="Difference">Incoming close minus outgoing close.</param>
/// <param name="Ratio">Incoming close over outgoing close.</param>
public readonly record struct RollGap(DateOnly RollDate, decimal Difference, decimal Ratio)
{
    /// <summary>Text such as <c>2027-03-12: +12.5 (×1.0025)</c>.</summary>
    public override string ToString()
        => string.Create(CultureInfo.InvariantCulture, $"{RollDate:yyyy-MM-dd}: {Difference:+0.#########;-0.#########;0} (×{Ratio})");
}
