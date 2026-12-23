namespace Njord.Domain.Trading;

/// <summary>How long an order stays valid (TRD-05).</summary>
public enum TimeInForce
{
    /// <summary>
    /// Until the close of the trading day; of the next one when it is sent while the market is closed between two days.
    /// </summary>
    Day = 1,

    /// <summary>Until it is filled or cancelled, or the instrument stops trading.</summary>
    GoodTillCancelled = 2,

    /// <summary>What can be filled at once is; the rest is cancelled.</summary>
    ImmediateOrCancel = 3,

    /// <summary>Filled at once in full, or cancelled.</summary>
    FillOrKill = 4,
}
