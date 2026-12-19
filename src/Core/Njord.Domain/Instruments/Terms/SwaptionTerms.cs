using Njord.Domain.Instruments.Conventions;

namespace Njord.Domain.Instruments.Terms;

/// <summary>
/// Terms of a standard swaption: an option, expiring after a tenor, to enter a standard swap. Standard swaptions are
/// quoted at the money, usually in normal volatility; the strike of a negotiated swaption belongs to the trade.
/// European exercise only for now; Bermudan swaptions come later.
/// </summary>
public sealed record SwaptionTerms : InstrumentTerms
{
    /// <summary>Creates swaption terms.</summary>
    /// <exception cref="ArgumentException">A field is missing, undefined or not set, or the style is not European.</exception>
    public SwaptionTerms(Tenor expiry, SwapTerms underlyingSwap, SwaptionType type, ExerciseStyle style, SwaptionSettlement settlement)
    {
        if (!expiry.IsDefined)
        {
            throw new ArgumentException("A swaption needs an expiry.", nameof(expiry));
        }

        if (Guard.Defined(style) != ExerciseStyle.European)
        {
            throw new ArgumentException($"Only European swaptions are supported, not {style}.", nameof(style));
        }

        Expiry = expiry;
        UnderlyingSwap = Guard.NotNull(underlyingSwap);
        Type = Guard.Defined(type);
        Style = style;
        Settlement = Guard.Defined(settlement);
    }

    /// <inheritdoc />
    public override AssetClass AssetClass
        => AssetClass.Swaption;

    /// <summary>Time to expiry, e.g. <c>1Y</c> in a 1Y10Y swaption.</summary>
    public Tenor Expiry { get; }

    /// <summary>Swap entered at exercise, e.g. the 10-year swap in a 1Y10Y swaption.</summary>
    public SwapTerms UnderlyingSwap { get; }

    /// <summary>Payer or receiver.</summary>
    public SwaptionType Type { get; }

    /// <summary>Exercise style.</summary>
    public ExerciseStyle Style { get; }

    /// <summary>Physical or cash settlement.</summary>
    public SwaptionSettlement Settlement { get; }
}
