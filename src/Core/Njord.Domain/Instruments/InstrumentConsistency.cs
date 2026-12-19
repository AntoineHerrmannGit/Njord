using Njord.Domain.Instruments.Terms;

namespace Njord.Domain.Instruments;

/// <summary>
/// Rules that tie the common part of an instrument to its asset-class terms: what a single terms record cannot check
/// on its own.
/// </summary>
internal static class InstrumentConsistency
{
    private const decimal PercentOfParDivisor = 100m;

    /// <summary>Describes the first inconsistency found, or returns null when the definition is consistent.</summary>
    public static string? FindError(
        InstrumentId id, Currency currency, QuoteConvention quotation, TradingRules? trading, InstrumentTerms terms)
        => terms switch
        {
            IndexTerms when trading is not null
                => "An index is not tradable: it has no trading rules.",
            OptionTerms option when option.Underlying == id
                => "An option cannot be its own underlying.",
            FutureTerms { Underlying: { } underlying } when underlying == id
                => "A future cannot be its own underlying.",
            FxTerms fx when fx.QuoteCurrency != currency
                => $"An FX pair is quoted in its quote currency {fx.QuoteCurrency}, not {currency}.",
            BondTerms bond when quotation == QuoteConvention.PercentOfPar && trading is not null
                && trading.Multiplier != bond.FaceValue / PercentOfParDivisor
                => $"A bond quoted in percent of par has a multiplier of face value / 100 ({bond.FaceValue / PercentOfParDivisor}).",
            RepoTerms { Collateral: SpecificCollateral collateral } when collateral.Bond == id
                => "A repo cannot be its own collateral.",
            SwapTerms swap when swap.PayLeg.Currency != currency && swap.ReceiveLeg.Currency != currency
                => $"A swap is quoted in the currency of one of its legs, not {currency}.",
            SwaptionTerms swaption when swaption.UnderlyingSwap.PayLeg.Currency != currency
                && swaption.UnderlyingSwap.ReceiveLeg.Currency != currency
                => $"A swaption is quoted in the currency of its underlying swap, not {currency}.",
            _ => null,
        };
}
