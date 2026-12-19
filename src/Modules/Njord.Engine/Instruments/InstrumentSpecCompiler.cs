using System.Diagnostics.CodeAnalysis;
using Njord.Domain.Instruments;
using Njord.Domain.Instruments.Terms;
using Njord.Domain.Numerics;
using Njord.Domain.Time;

namespace Njord.Engine.Instruments;

/// <summary>
/// Compiles an <see cref="Instrument"/> into its hot-path <see cref="InstrumentSpec"/>, once per session, outside the hot
/// path. Expected failures (instrument not tradable, multiplier not representable) are returned, not thrown.
/// </summary>
public static class InstrumentSpecCompiler
{
    /// <summary>Compiles <paramref name="instrument"/>; false, with the rejection, when it cannot be traded.</summary>
    /// <remarks>The tick table of a compiled instrument is registered in <paramref name="tickTables"/>.</remarks>
    public static bool TryCompile(
        Instrument instrument,
        TickTableCatalog tickTables,
        out InstrumentSpec spec,
        [NotNullWhen(false)] out InstrumentRejection? rejection)
    {
        ArgumentNullException.ThrowIfNull(instrument);
        ArgumentNullException.ThrowIfNull(tickTables);
        spec = default;

        var trading = instrument.Trading;
        if (trading is null)
        {
            rejection = Reject(instrument, InstrumentRejectionReason.NotTradable, "The instrument has no trading rules.");
            return false;
        }

        if (!Multiplier.TryFromDecimal(trading.Multiplier, out var multiplier))
        {
            rejection = Reject(
                instrument,
                InstrumentRejectionReason.UnsupportedMultiplier,
                $"The multiplier {trading.Multiplier} has more than six decimal places or is out of range.");
            return false;
        }

        var option = instrument.Terms as OptionTerms;
        var fx = instrument.Terms as FxTerms;
        spec = new InstrumentSpec(
            instrument.Id,
            instrument.Venue,
            instrument.Currency,
            instrument.AssetClass,
            instrument.Quotation,
            tickTables.Register(trading.TickTable),
            trading.LotSize,
            multiplier,
            TradableUntil(instrument),
            Underlying(instrument.Terms),
            option?.Strike ?? Price.Undefined,
            option?.Right ?? OptionRight.None,
            option?.Style ?? ExerciseStyle.None,
            fx?.BaseCurrency ?? Currency.None,
            fx?.QuoteCurrency ?? Currency.None);
        rejection = null;
        return true;
    }

    private static Timestamp TradableUntil(Instrument instrument)
    {
        var endOfListing = instrument.Listing.Until ?? Timestamp.MaxValue;
        DateOnly? lastTradingDate = instrument.Terms switch
        {
            FutureTerms future => future.LastTradingDate,
            OptionTerms option => option.ExpiryDate,
            _ => null,
        };

        if (lastTradingDate is null)
        {
            return endOfListing;
        }

        // Until trading calendars give closing times, a derivative trades until the end of its last day, in UTC.
        var endOfLastTradingDay = EndOfDay(lastTradingDate.Value);
        return endOfLastTradingDay < endOfListing ? endOfLastTradingDay : endOfListing;
    }

    private static Timestamp EndOfDay(DateOnly date)
        => Timestamp.FromDateTime(date.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));

    private static InstrumentId Underlying(InstrumentTerms terms)
        => terms switch
        {
            OptionTerms option => option.Underlying,
            FutureTerms future => future.Underlying ?? InstrumentId.None,
            _ => InstrumentId.None,
        };

    private static InstrumentRejection Reject(Instrument instrument, InstrumentRejectionReason reason, string message)
        => new(instrument.Id, instrument.Name, reason, message);
}
