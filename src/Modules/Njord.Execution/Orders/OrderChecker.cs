using Njord.Domain.Calendars;
using Njord.Domain.Instruments;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using Njord.Domain.Trading;

namespace Njord.Execution.Orders;

/// <summary>
/// Checks that a venue could take an order: instrument of the session, quantity in lots, prices on the tick grid,
/// validity. Risk limits are not its business. No allocation, for the hot path.
/// </summary>
public sealed class OrderChecker
{
    private readonly InstrumentSpecTable _specs;
    private readonly TickTableSet _tickTables;
    private readonly TradingSessionSet _sessions;

    /// <summary>Creates a checker for the instruments of a session.</summary>
    public OrderChecker(InstrumentSpecTable specs, TickTableSet tickTables, TradingSessionSet sessions)
    {
        _specs = specs;
        _tickTables = tickTables;
        _sessions = sessions;
    }

    /// <summary>Why <paramref name="request"/> must be refused at <paramref name="time"/>, or <see cref="OrderRejectionReason.None"/>.</summary>
    public OrderRejectionReason Check(in OrderRequest request, Timestamp time)
    {
        if (!_specs.TryGetSlot(request.Instrument, out var slot))
        {
            return OrderRejectionReason.UnknownInstrument;
        }

        ref readonly var spec = ref _specs[slot];
        if (!spec.IsTradableAt(time))
        {
            return OrderRejectionReason.InstrumentNoLongerTrades;
        }

        if (!request.Quantity.IsPositive)
        {
            return OrderRejectionReason.QuantityNotPositive;
        }

        if (request.Quantity.Raw % spec.LotSize.Raw != 0)
        {
            return OrderRejectionReason.QuantityOffLot;
        }

        if (request.LimitPrice.IsDefined != request.HasLimit || request.StopPrice.IsDefined != request.HasStop)
        {
            return OrderRejectionReason.PricesDoNotFitType;
        }

        if (IsOffTick(in spec, request.LimitPrice) || IsOffTick(in spec, request.StopPrice))
        {
            return OrderRejectionReason.PriceOffTick;
        }

        if (request.IsImmediate && request.HasStop)
        {
            return OrderRejectionReason.StopCannotBeImmediate;
        }

        if (request.IsImmediate && !_sessions.IsOpen(spec.Calendar, time))
        {
            return OrderRejectionReason.MarketClosed;
        }

        return OrderRejectionReason.None;
    }

    /// <summary>
    /// End of the validity, excluded, of <paramref name="request"/> sent at <paramref name="time"/>: never after the
    /// instrument stops trading. <paramref name="request"/> passed <see cref="Check"/>.
    /// </summary>
    public Timestamp ExpiryOf(in OrderRequest request, Timestamp time)
    {
        if (!_specs.TryGetSlot(request.Instrument, out var slot))
        {
            throw new ArgumentException($"{request.Instrument} is not an instrument of the session.", nameof(request));
        }

        ref readonly var spec = ref _specs[slot];
        if (request.TimeInForce == TimeInForce.GoodTillCancelled)
        {
            return spec.TradableUntil;
        }

        // After the last day of the session set, nothing trades any more: the order just waits.
        var isDayKnown = _sessions.TryGetDayClose(spec.Calendar, time, out var close);
        return isDayKnown && close < spec.TradableUntil ? close : spec.TradableUntil;
    }

    private bool IsOffTick(in InstrumentSpec spec, Price price)
        => price.IsDefined && !_tickTables.IsOnTick(spec.TickTable, price);
}
