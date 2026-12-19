using Njord.Domain.Currencies;
using Njord.Domain.Instruments;
using Njord.Domain.Numerics;
using Njord.Domain.Time;

namespace Njord.Domain.CorporateActions;

/// <summary>A dividend paid in cash: an amount per share, detached on the ex-date and paid on the payment date.</summary>
public sealed record CashDividend : CorporateAction
{
    /// <summary>Creates a cash dividend.</summary>
    /// <param name="instrument">The share.</param>
    /// <param name="exDate">First trading day without the dividend.</param>
    /// <param name="recordedAt">When Njord recorded it.</param>
    /// <param name="amountPerShare">Gross amount per share, in the currency of the share's prices.</param>
    /// <param name="paymentDate">Day the cash is paid, on or after the ex-date.</param>
    /// <exception cref="ArgumentException">The amount is not strictly positive or the payment is before the ex-date.</exception>
    public CashDividend(InstrumentId instrument, DateOnly exDate, Timestamp recordedAt, Money amountPerShare, DateOnly paymentDate)
        : base(instrument, exDate, recordedAt)
    {
        if (amountPerShare.Amount <= 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(amountPerShare), amountPerShare, "A dividend must be strictly positive.");
        }

        if (paymentDate < exDate)
        {
            throw new ArgumentException($"A dividend is paid on or after its ex-date ({paymentDate:yyyy-MM-dd}).", nameof(paymentDate));
        }

        AmountPerShare = amountPerShare;
        PaymentDate = paymentDate;
    }

    /// <summary>Gross amount per share.</summary>
    public Money AmountPerShare { get; }

    /// <summary>Day the cash is paid.</summary>
    public DateOnly PaymentDate { get; }

    /// <inheritdoc />
    public override bool IsCapitalChange
        => false;

    /// <summary>(close − dividend) / close, the close being in the currency of the dividend.</summary>
    public override bool TryGetPriceFactor(AdjustmentPrices prices, out decimal factor)
        => TryGetDetachmentFactor(prices.CloseBeforeExDate, AmountPerShare.Amount, out factor);

    /// <summary>The dividend times the shares held, paid on the payment date.</summary>
    public override IReadOnlyList<Entitlement> EntitlementsFor(Quantity held)
        => [new CashEntitlement(AmountPerShare * held.ToDecimal(), PaymentDate)];

    /// <summary>Text such as <c>Dividend 0.24 USD of #1842 on 2026-06-15</c>.</summary>
    public override string ToString()
        => $"Dividend {AmountPerShare} of {Instrument} on {ExDate:yyyy-MM-dd}";
}
