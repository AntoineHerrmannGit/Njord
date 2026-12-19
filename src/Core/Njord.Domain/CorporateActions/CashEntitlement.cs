using Njord.Domain.Currencies;

namespace Njord.Domain.CorporateActions;

/// <summary>Cash credited on the payment date, negative when owed by a short position.</summary>
public sealed record CashEntitlement : Entitlement
{
    /// <summary>Creates a cash entitlement.</summary>
    public CashEntitlement(Money amount, DateOnly date)
        : base(date)
        => Amount = amount;

    /// <summary>The amount credited.</summary>
    public Money Amount { get; }

    /// <summary>Text such as <c>240 USD on 2026-06-30</c>.</summary>
    public override string ToString()
        => $"{Amount} on {Date:yyyy-MM-dd}";
}
