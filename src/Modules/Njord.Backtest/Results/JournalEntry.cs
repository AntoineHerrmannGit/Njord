using Njord.Domain.CorporateActions;
using Njord.Domain.Instruments;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using Njord.Domain.Trading;
using Njord.Portfolio.Derivatives;

namespace Njord.Backtest.Results;

/// <summary>One line of the journal of a backtest: what happened to an order, a derivative or a share, and when.</summary>
public sealed record JournalEntry
{
    private JournalEntry(Timestamp time, string kind, InstrumentId instrument)
    {
        Time = time;
        Kind = kind;
        Instrument = instrument;
    }

    /// <summary>When it happened.</summary>
    public Timestamp Time { get; }

    /// <summary>
    /// What happened: a name of <see cref="OrderEventKind"/>, of <see cref="DerivativeEventKind"/>, or the type of a
    /// corporate action.
    /// </summary>
    public string Kind { get; }

    /// <summary>The instrument.</summary>
    public InstrumentId Instrument { get; }

    /// <summary>The order; null when none is concerned.</summary>
    public long? Order { get; private init; }

    /// <summary>The side of the order.</summary>
    public OrderSide? Side { get; private init; }

    /// <summary>Quantity asked for, filled, or ended.</summary>
    public Quantity? Quantity { get; private init; }

    /// <summary>Price of a fill, or value of a derivative that ended.</summary>
    public decimal? Price { get; private init; }

    /// <summary>Fees of a fill, in the currency of the instrument.</summary>
    public decimal? Fees { get; private init; }

    /// <summary>What the other fields do not say, for a reader.</summary>
    public string? Detail { get; private init; }

    /// <summary>The line of an event of an order.</summary>
    public static JournalEntry Of(in Order order, in OrderEvent orderEvent)
    {
        var entry = new JournalEntry(orderEvent.Time, orderEvent.Kind.ToString(), order.Request.Instrument) { Order = order.Id.Value, Side = order.Request.Side };
        return orderEvent.Kind switch
        {
            OrderEventKind.Submitted or OrderEventKind.Amended => entry with { Quantity = orderEvent.Request.Quantity, Detail = TermsOf(orderEvent.Request) },
            OrderEventKind.Filled => entry with { Quantity = orderEvent.Quantity, Price = orderEvent.Price.ToDecimal(), Fees = orderEvent.Fees },
            OrderEventKind.Rejected => entry with { Detail = orderEvent.Reason.ToString() },
            _ => entry,
        };
    }

    /// <summary>The line of a derivative that ended.</summary>
    public static JournalEntry Of(Timestamp time, in DerivativeEvent derivativeEvent)
    {
        var delivery = derivativeEvent.Underlying.IsAssigned ? $"{derivativeEvent.Delivered} of {derivativeEvent.Underlying}" : null;
        return new JournalEntry(time, derivativeEvent.Kind.ToString(), derivativeEvent.Instrument)
        {
            Quantity = derivativeEvent.Quantity,
            Price = derivativeEvent.Value,
            Detail = delivery,
        };
    }

    /// <summary>The line of a corporate action applied to a position of <paramref name="held"/>.</summary>
    public static JournalEntry Of(Timestamp time, CorporateAction action, Quantity held)
    {
        ArgumentNullException.ThrowIfNull(action);
        return new JournalEntry(time, action.GetType().Name, action.Instrument) { Quantity = held, Detail = action.ToString() };
    }

    private static string TermsOf(OrderRequest request)
    {
        var limit = request.HasLimit ? $" limit {request.LimitPrice}" : "";
        var stop = request.HasStop ? $" stop {request.StopPrice}" : "";
        return $"{request.Type}{limit}{stop} {request.TimeInForce}";
    }
}
