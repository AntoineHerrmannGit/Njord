using Njord.Domain.Numerics;
using Njord.Domain.Time;

namespace Njord.Domain.Trading;

/// <summary>
/// The state of an order after some of its events. It never changes: <see cref="After"/> gives the next state, so
/// replaying the events of an order gives the same state again. An event that cannot follow the current state is a bug.
/// </summary>
public readonly record struct Order
{
    private Order(in OrderEvent submission)
    {
        Id = submission.Order;
        Request = submission.Request;
        SubmittedAt = submission.Time;
        TermsSince = submission.Time;
        UpdatedAt = submission.Time;
        ExpiresAt = submission.ExpiresAt;
        Status = OrderStatus.Submitted;
    }

    /// <summary>Identity of the order.</summary>
    public OrderId Id { get; }

    /// <summary>Its current terms.</summary>
    public OrderRequest Request { get; private init; }

    /// <summary>When it was sent.</summary>
    public Timestamp SubmittedAt { get; }

    /// <summary>When its current terms were sent: its submission, or its last amendment.</summary>
    public Timestamp TermsSince { get; private init; }

    /// <summary>When its last event happened.</summary>
    public Timestamp UpdatedAt { get; private init; }

    /// <summary>End of its validity, excluded.</summary>
    public Timestamp ExpiresAt { get; }

    /// <summary>Where it stands.</summary>
    public OrderStatus Status { get; private init; }

    /// <summary>Why it was rejected; <see cref="OrderRejectionReason.None"/> otherwise.</summary>
    public OrderRejectionReason RejectionReason { get; private init; }

    /// <summary>True once the market reached the stop price; always false without a stop.</summary>
    public bool IsTriggered { get; private init; }

    /// <summary>Quantity filled so far.</summary>
    public Quantity FilledQuantity { get; private init; }

    /// <summary>Sum of price × quantity over the fills.</summary>
    public Notional FilledNotional { get; private init; }

    /// <summary>Fees and taxes of the fills, in the currency of the instrument.</summary>
    public decimal Fees { get; private init; }

    /// <summary>Quantity not filled yet, whether the order is still open or not.</summary>
    public Quantity RemainingQuantity
        => Request.Quantity - FilledQuantity;

    /// <summary>True while the order can still be filled, amended or cancelled.</summary>
    public bool IsOpen
        => Status is OrderStatus.Submitted or OrderStatus.Working;

    /// <summary>True when the venue may fill the order: accepted, and its stop, if any, was reached.</summary>
    public bool IsFillable
        => Status == OrderStatus.Working && (IsTriggered || !Request.HasStop);

    /// <summary>Average price of the fills, truncated to nine decimals; undefined before the first one.</summary>
    public Price AverageFillPrice
        => FilledQuantity.IsPositive ? new Price((long)(FilledNotional.Raw / FilledQuantity.Raw)) : Price.Undefined;

    /// <summary>The state of an order just sent.</summary>
    /// <exception cref="ArgumentException"><paramref name="submission"/> is not a submission.</exception>
    public static Order From(in OrderEvent submission)
    {
        if (submission.Kind != OrderEventKind.Submitted)
        {
            throw new ArgumentException($"An order starts by its submission, not by {submission.Kind}.", nameof(submission));
        }

        return new Order(in submission);
    }

    /// <summary>The state of the order after <paramref name="next"/>.</summary>
    /// <exception cref="InvalidOperationException"><paramref name="next"/> cannot follow the current state.</exception>
    public Order After(in OrderEvent next)
    {
        if (next.Order != Id || next.Time < UpdatedAt || !CanBeFollowedBy(in next))
        {
            throw new InvalidOperationException($"{next.Kind} of {next.Order} at {next.Time} cannot follow {Status} of {Id} at {UpdatedAt}.");
        }

        var updated = this with { UpdatedAt = next.Time };
        return next.Kind switch
        {
            OrderEventKind.Accepted => updated with { Status = OrderStatus.Working },
            OrderEventKind.Rejected => updated with { Status = OrderStatus.Rejected, RejectionReason = next.Reason },
            OrderEventKind.Triggered => updated with { IsTriggered = true },
            OrderEventKind.Filled => updated.FilledBy(in next),
            OrderEventKind.Amended => updated with { Request = next.Request, TermsSince = next.Time },
            OrderEventKind.Cancelled => updated with { Status = OrderStatus.Cancelled },
            OrderEventKind.Expired => updated with { Status = OrderStatus.Expired },
            _ => throw new InvalidOperationException($"{next.Kind} is not an event that changes an order."),
        };
    }

    private bool CanBeFollowedBy(in OrderEvent next)
        => next.Kind switch
        {
            OrderEventKind.Accepted => Status == OrderStatus.Submitted,
            OrderEventKind.Rejected => Status == OrderStatus.Submitted,
            OrderEventKind.Triggered => Status == OrderStatus.Working && Request.HasStop && !IsTriggered,
            OrderEventKind.Filled => IsFillable && next.Price.IsDefined && next.Quantity.IsPositive && next.Quantity <= RemainingQuantity,
            OrderEventKind.Amended => IsOpen && next.Request.Quantity > FilledQuantity,
            OrderEventKind.Cancelled => IsOpen,
            OrderEventKind.Expired => IsOpen,
            _ => false,
        };

    private Order FilledBy(in OrderEvent fill)
    {
        var filled = FilledQuantity + fill.Quantity;
        return this with
        {
            FilledQuantity = filled,
            FilledNotional = FilledNotional + Notional.Of(fill.Price, fill.Quantity),
            Fees = Fees + fill.Fees,
            Status = filled == Request.Quantity ? OrderStatus.Filled : Status,
        };
    }
}
