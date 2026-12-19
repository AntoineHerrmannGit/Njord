using Njord.Domain.Instruments.Conventions;

namespace Njord.Domain.Instruments.Terms;

/// <summary>
/// Terms of a standard swap of given tenor: interest rate swap (fixed against floating), overnight index swap, basis
/// swap (floating against floating) or cross-currency swap (legs in two currencies, notionals exchanged). Dates,
/// notional and rate of a negotiated swap belong to the trade, not to the standard product.
/// </summary>
public sealed record SwapTerms : InstrumentTerms
{
    /// <summary>Creates swap terms.</summary>
    /// <exception cref="ArgumentException">
    /// A field is missing or undefined, or the notional exchange does not match the leg currencies.
    /// </exception>
    public SwapTerms(Tenor maturity, SwapLeg payLeg, SwapLeg receiveLeg, int spotLagDays, NotionalExchange notionalExchange)
    {
        if (!maturity.IsDefined)
        {
            throw new ArgumentException("A swap needs a maturity.", nameof(maturity));
        }

        PayLeg = Guard.NotNull(payLeg);
        ReceiveLeg = Guard.NotNull(receiveLeg);
        if (!Enum.IsDefined(notionalExchange))
        {
            throw new ArgumentException($"'{notionalExchange}' is not a valid notional exchange.", nameof(notionalExchange));
        }

        var crossCurrency = payLeg.Currency != receiveLeg.Currency;
        if (crossCurrency != (notionalExchange == NotionalExchange.InitialAndFinal))
        {
            throw new ArgumentException(
                crossCurrency ? "A cross-currency swap exchanges its notionals." : "A single-currency swap does not exchange notionals.",
                nameof(notionalExchange));
        }

        Maturity = maturity;
        SpotLagDays = Guard.NonNegative(spotLagDays);
        NotionalExchange = notionalExchange;
    }

    /// <inheritdoc />
    public override AssetClass AssetClass
        => AssetClass.Swap;

    /// <summary>Tenor from the start date, e.g. <c>10Y</c>.</summary>
    public Tenor Maturity { get; }

    /// <summary>Leg paid by the holder.</summary>
    public SwapLeg PayLeg { get; }

    /// <summary>Leg received by the holder.</summary>
    public SwapLeg ReceiveLeg { get; }

    /// <summary>Business days from trade to start, e.g. 2.</summary>
    public int SpotLagDays { get; }

    /// <summary>Whether notionals are exchanged.</summary>
    public NotionalExchange NotionalExchange { get; }

    /// <summary>True when the legs are in two currencies.</summary>
    public bool IsCrossCurrency
        => PayLeg.Currency != ReceiveLeg.Currency;
}
