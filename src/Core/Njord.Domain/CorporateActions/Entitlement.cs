namespace Njord.Domain.CorporateActions;

/// <summary>What a position receives, or owes when short, from a corporate action, and when.</summary>
public abstract record Entitlement
{
    /// <summary>Creates an entitlement.</summary>
    protected Entitlement(DateOnly date)
        => Date = date;

    /// <summary>The day the position changes: the ex-date for shares, the payment date for cash.</summary>
    public DateOnly Date { get; }
}
