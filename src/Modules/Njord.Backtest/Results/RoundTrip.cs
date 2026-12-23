using Njord.Domain.Currencies;
using Njord.Domain.Instruments;
using Njord.Domain.Time;
using Njord.Domain.Trading;

namespace Njord.Backtest.Results;

/// <summary>
/// A position from its first unit to its last one, whatever the number of orders in between. A position that changes
/// side ends one round trip and starts another.
/// </summary>
/// <param name="Instrument">The instrument.</param>
/// <param name="Side">Buy for a long position, sell for a short one.</param>
/// <param name="OpenedAt">When it was opened.</param>
/// <param name="ClosedAt">When it was closed.</param>
/// <param name="Profit">What it brought, dividends included and fees deducted, in the settlement currency of the instrument.</param>
/// <param name="ProfitInBase">The same in the base currency, at the rate of the close; null when there was no rate.</param>
public sealed record RoundTrip(
    InstrumentId Instrument,
    OrderSide Side,
    Timestamp OpenedAt,
    Timestamp ClosedAt,
    Money Profit,
    decimal? ProfitInBase);
