using System.Runtime.CompilerServices;
using Njord.Domain.Calendars;
using Njord.Domain.Instruments.Terms;
using Njord.Domain.Numerics;
using Njord.Domain.Time;

namespace Njord.Domain.Instruments;

/// <summary>
/// Compact projection of a tradable instrument for the hot path: fixed size (72 bytes), no reference, read by reference
/// from a per-session table. Holds every fixed-size field useful while trading; variable-size terms (swap legs, coupon
/// descriptions, codes) stay on <see cref="Instrument"/>. Fields that do not apply are empty: no underlying, an
/// undefined strike, no FX currencies.
/// </summary>
public readonly record struct InstrumentSpec
{
    private readonly byte _assetClass;
    private readonly byte _quotation;
    private readonly byte _optionRight;
    private readonly byte _exerciseStyle;

    /// <summary>Creates a spec; built by the session compiler from a validated <see cref="Instrument"/>.</summary>
    public InstrumentSpec(
        InstrumentId id,
        Venue venue,
        Currency currency,
        AssetClass assetClass,
        QuoteConvention quotation,
        TickTableId tickTable,
        TradingCalendarId calendar,
        Quantity lotSize,
        Multiplier multiplier,
        Timestamp tradableUntil,
        InstrumentId underlying,
        Price strike,
        OptionRight optionRight,
        ExerciseStyle exerciseStyle,
        Currency baseCurrency,
        Currency quoteCurrency)
    {
        Id = id;
        Venue = venue;
        Currency = currency;
        _assetClass = (byte)assetClass;
        _quotation = (byte)quotation;
        TickTable = tickTable;
        Calendar = calendar;
        LotSize = lotSize;
        Multiplier = multiplier;
        TradableUntil = tradableUntil;
        Underlying = underlying;
        Strike = strike;
        _optionRight = (byte)optionRight;
        _exerciseStyle = (byte)exerciseStyle;
        BaseCurrency = baseCurrency;
        QuoteCurrency = quoteCurrency;
    }

    /// <summary>Instrument identity.</summary>
    public InstrumentId Id { get; }

    /// <summary>Venue orders are routed to.</summary>
    public Venue Venue { get; }

    /// <summary>Currency of prices and exposures.</summary>
    public Currency Currency { get; }

    /// <summary>Broad category.</summary>
    public AssetClass AssetClass
        => (AssetClass)_assetClass;

    /// <summary>What a quoted price means.</summary>
    public QuoteConvention Quotation
        => (QuoteConvention)_quotation;

    /// <summary>Tick table of the instrument in the session <see cref="TickTableSet"/>, for order validation and rounding.</summary>
    public TickTableId TickTable { get; }

    /// <summary>
    /// Trading hours of the instrument in the session <see cref="TradingSessionSet"/>; <see cref="TradingCalendarId.Continuous"/>
    /// when it trades at any time.
    /// </summary>
    public TradingCalendarId Calendar { get; }

    /// <summary>Quantity step, for order validation.</summary>
    public Quantity LotSize { get; }

    /// <summary>Value of one point of price for one unit of quantity.</summary>
    public Multiplier Multiplier { get; }

    /// <summary>End of trading, excluded: close of the last trading day of a derivative, or end of listing.</summary>
    public Timestamp TradableUntil { get; }

    /// <summary>Underlying of an option or a future; <see cref="InstrumentId.None"/> otherwise.</summary>
    public InstrumentId Underlying { get; }

    /// <summary>Strike of an option; <see cref="Price.Undefined"/> otherwise.</summary>
    public Price Strike { get; }

    /// <summary>Call or put for an option; <see cref="OptionRight.None"/> otherwise.</summary>
    public OptionRight OptionRight
        => (OptionRight)_optionRight;

    /// <summary>Exercise style of an option; <see cref="ExerciseStyle.None"/> otherwise.</summary>
    public ExerciseStyle ExerciseStyle
        => (ExerciseStyle)_exerciseStyle;

    /// <summary>Base currency of an FX pair; <see cref="Currency.None"/> otherwise.</summary>
    public Currency BaseCurrency { get; }

    /// <summary>Quote currency of an FX pair; <see cref="Currency.None"/> otherwise.</summary>
    public Currency QuoteCurrency { get; }

    /// <summary>
    /// True while the instrument can still trade at <paramref name="time"/>: before its expiry or delisting. Whether its
    /// market is in session is checked with <see cref="TradingSessionSet.IsOpen"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool IsTradableAt(Timestamp time)
        => time < TradableUntil;

    /// <summary>Exposure of <paramref name="quantity"/> at <paramref name="price"/>: price × quantity × multiplier.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Exposure ExposureOf(Price price, Quantity quantity)
        => Exposure.Of(price, quantity, Multiplier);
}
