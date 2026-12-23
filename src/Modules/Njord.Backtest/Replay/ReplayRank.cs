namespace Njord.Backtest.Replay;

/// <summary>
/// Order of events known at the same instant. Bars come first, because they describe what happened before it: a bar
/// ending at the close belongs to the session that closes. A session closes before the next one opens; in
/// between, contracts expire at the last prices, then corporate actions change them. A session is open for what is quoted and traded at its very first instant.
/// </summary>
internal enum ReplayRank
{
    /// <summary>A bar that ends.</summary>
    Bar = 1,

    /// <summary>A session that closes.</summary>
    SessionClose = 2,

    /// <summary>A future or an option that expires.</summary>
    Expiry = 3,

    /// <summary>A corporate action that takes effect.</summary>
    CorporateAction = 4,

    /// <summary>A session that opens.</summary>
    SessionOpen = 5,

    /// <summary>A quote, before the trades it may explain.</summary>
    Quote = 6,

    /// <summary>A trade.</summary>
    Trade = 7,
}
