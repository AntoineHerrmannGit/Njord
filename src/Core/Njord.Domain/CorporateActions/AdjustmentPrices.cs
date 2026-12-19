using Njord.Domain.Numerics;

namespace Njord.Domain.CorporateActions;

/// <summary>
/// Market prices a price adjustment factor depends on: the close of the last trading day before the ex-date and, for a
/// spin-off, the first price of the instrument received.
/// </summary>
/// <param name="CloseBeforeExDate">Close of the last trading day before the ex-date.</param>
/// <param name="ReceivedInstrumentPrice">First price of the instrument received in a spin-off; undefined otherwise.</param>
public readonly record struct AdjustmentPrices(Price CloseBeforeExDate, Price ReceivedInstrumentPrice)
{
    /// <summary>Prices for an action that needs only the close before the ex-date.</summary>
    public static AdjustmentPrices FromClose(Price closeBeforeExDate)
        => new(closeBeforeExDate, Price.Undefined);
}
