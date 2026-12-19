namespace Njord.Domain.Instruments.Terms;

/// <summary>Whether a swap exchanges its notionals, as cross-currency swaps do.</summary>
public enum NotionalExchange
{
    /// <summary>No exchange: single-currency swaps.</summary>
    None = 0,

    /// <summary>Notionals exchanged at the start and back at maturity: cross-currency swaps.</summary>
    InitialAndFinal = 1,
}
