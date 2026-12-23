using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Backtest.Replay;

/// <summary>The end of a future or an option, once its last prices are known.</summary>
/// <param name="EffectiveAt">The instant it is settled.</param>
/// <param name="Instrument">The contract.</param>
/// <param name="AssetClass">Its class: an option on a future is settled before the future it delivers.</param>
public sealed record ScheduledExpiry(Timestamp EffectiveAt, InstrumentId Instrument, AssetClass AssetClass)
{
    /// <summary>
    /// Places the expiry of <paramref name="spec"/> at the end of its last trading day, or at the end of the bar then
    /// under way: a daily bar gives the last price only at midnight UTC.
    /// </summary>
    /// <param name="spec">A future or an option.</param>
    /// <param name="priceData">The data that gives the prices of the contract and of its underlying.</param>
    /// <exception cref="ArgumentException">The instrument does not expire.</exception>
    public static ScheduledExpiry Of(in InstrumentSpec spec, IEnumerable<MarketDataType> priceData)
    {
        ArgumentNullException.ThrowIfNull(priceData);
        if (spec.AssetClass != AssetClass.Future && spec.AssetClass != AssetClass.Option)
        {
            throw new ArgumentException($"{spec.Id} is of class {spec.AssetClass}: it does not expire.", nameof(spec));
        }

        var end = spec.TradableUntil;
        var effectiveAt = end;
        foreach (var type in priceData)
        {
            if (type.BarPeriod is null)
            {
                continue;
            }

            var length = type.BarPeriod.Value.Length.Nanoseconds;
            var elapsed = end.Nanoseconds % length;
            var endOfBar = elapsed == 0 ? end : new Timestamp(end.Nanoseconds - elapsed + length);
            if (endOfBar > effectiveAt)
            {
                effectiveAt = endOfBar;
            }
        }

        return new ScheduledExpiry(effectiveAt, spec.Id, spec.AssetClass);
    }
}
