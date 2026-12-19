using Njord.Domain.Instruments;
using Njord.Domain.Numerics;

namespace Njord.Domain.CorporateActions;

/// <summary>
/// Shares added to a position on the ex-date, negative when removed (reverse split) or owed (short position): the price
/// drops at the opening of the ex-date, so the shares must be held from then for the P&amp;L to stay continuous.
/// </summary>
public sealed record ShareEntitlement : Entitlement
{
    /// <summary>Creates a share entitlement.</summary>
    public ShareEntitlement(InstrumentId instrument, Quantity quantity, DateOnly date)
        : base(date)
    {
        Instrument = Guard.Assigned(instrument);
        Quantity = quantity;
    }

    /// <summary>The instrument received: the same one for a split, another one for a spin-off or rights.</summary>
    public InstrumentId Instrument { get; }

    /// <summary>The quantity added to the position.</summary>
    public Quantity Quantity { get; }

    /// <summary>Text such as <c>+300 #1842 on 2026-06-15</c>.</summary>
    public override string ToString()
        => $"{Quantity} {Instrument} on {Date:yyyy-MM-dd}";
}
