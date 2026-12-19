namespace Njord.Domain.Instruments.Terms;

/// <summary>How a derivative settles at expiry.</summary>
public enum SettlementMethod
{
    /// <summary>Not set.</summary>
    None = 0,

    /// <summary>Cash difference against a settlement price.</summary>
    Cash = 1,

    /// <summary>Delivery of the underlying.</summary>
    Physical = 2,
}
