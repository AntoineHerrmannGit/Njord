using Njord.Domain.Instruments;

namespace Njord.Domain.Chains;

/// <summary>A roll: from <see cref="Date"/> on, <see cref="To"/> is held instead of <see cref="From"/>.</summary>
/// <param name="Date">First trading day the new contract is held.</param>
/// <param name="From">The contract left.</param>
/// <param name="To">The contract held from the roll date.</param>
public readonly record struct RollPoint(DateOnly Date, InstrumentId From, InstrumentId To)
{
    /// <summary>Text such as <c>2027-03-12: #11 → #12</c>.</summary>
    public override string ToString()
        => $"{Date:yyyy-MM-dd}: {From} → {To}";
}
