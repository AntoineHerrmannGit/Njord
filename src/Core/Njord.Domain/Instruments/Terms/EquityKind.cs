namespace Njord.Domain.Instruments.Terms;

/// <summary>Kind of listed equity.</summary>
public enum EquityKind
{
    /// <summary>Not set.</summary>
    None = 0,

    /// <summary>Ordinary shares.</summary>
    CommonStock = 1,

    /// <summary>Preferred shares.</summary>
    PreferredStock = 2,

    /// <summary>Exchange-traded fund.</summary>
    Etf = 3,

    /// <summary>Depositary receipt (ADR, GDR) on a foreign share.</summary>
    DepositaryReceipt = 4,

    /// <summary>Listed closed-end fund.</summary>
    Fund = 5,
}
