namespace Njord.Execution.Simulation;

/// <summary>
/// What a broker and the State take on an instrument; amounts are in its currency. The commission is the sum of its
/// three parts, or the minimum when it is higher; taxes come on top.
/// </summary>
public sealed record CommissionSchedule
{
    /// <summary>No fee at all.</summary>
    public static CommissionSchedule Free { get; } = new();

    /// <summary>Fixed amount of an order, once whatever its number of fills.</summary>
    public decimal PerOrder { get; init; }

    /// <summary>Amount for each unit: a share, a contract.</summary>
    public decimal PerUnit { get; init; }

    /// <summary>Fraction of the value traded, e.g. 0.0005 for 5 basis points.</summary>
    public decimal Rate { get; init; }

    /// <summary>Smallest commission of an order that was filled, even in part.</summary>
    public decimal Minimum { get; init; }

    /// <summary>Fraction of the value taken on purchases, e.g. 0.005 for the British stamp duty.</summary>
    public decimal PurchaseTaxRate { get; init; }

    /// <summary>Fraction of the value taken on sales.</summary>
    public decimal SaleTaxRate { get; init; }
}
