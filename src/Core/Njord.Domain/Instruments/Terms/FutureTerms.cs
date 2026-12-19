namespace Njord.Domain.Instruments.Terms;

/// <summary>Terms of a listed future.</summary>
public sealed record FutureTerms : InstrumentTerms
{
    /// <summary>Creates future terms.</summary>
    /// <exception cref="ArgumentException">A field is blank, undefined, not set or unassigned.</exception>
    public FutureTerms(
        string productCode, ContractMonth contractMonth, DateOnly lastTradingDate, SettlementMethod settlement, InstrumentId? underlying)
    {
        if (!contractMonth.IsDefined)
        {
            throw new ArgumentException("A future needs a contract month.", nameof(contractMonth));
        }

        ProductCode = Guard.Code(productCode);
        ContractMonth = contractMonth;
        LastTradingDate = lastTradingDate;
        Settlement = Guard.Defined(settlement);
        Underlying = underlying is null ? null : Guard.Assigned(underlying.Value, nameof(underlying));
    }

    /// <inheritdoc />
    public override AssetClass AssetClass
        => AssetClass.Future;

    /// <summary>Product the contract belongs to, e.g. <c>ES</c>: groups contracts into a chain for rolls.</summary>
    public string ProductCode { get; }

    /// <summary>Delivery month.</summary>
    public ContractMonth ContractMonth { get; }

    /// <summary>Last day the contract trades.</summary>
    public DateOnly LastTradingDate { get; }

    /// <summary>Cash or physical settlement.</summary>
    public SettlementMethod Settlement { get; }

    /// <summary>Underlying instrument, e.g. the index; null when it is not an instrument, as for commodities.</summary>
    public InstrumentId? Underlying { get; }
}
