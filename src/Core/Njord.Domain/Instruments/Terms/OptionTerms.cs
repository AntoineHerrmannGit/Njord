using Njord.Domain.Numerics;

namespace Njord.Domain.Instruments.Terms;

/// <summary>Terms of a listed option on a share, a future or an index.</summary>
public sealed record OptionTerms : InstrumentTerms
{
    /// <summary>Creates option terms.</summary>
    /// <exception cref="ArgumentException">A field is undefined, not set or unassigned.</exception>
    public OptionTerms(
        InstrumentId underlying, OptionRight right, Price strike, ExerciseStyle style, DateOnly expiryDate, SettlementMethod settlement)
    {
        if (!strike.IsDefined)
        {
            throw new ArgumentException("An option needs a strike.", nameof(strike));
        }

        Underlying = Guard.Assigned(underlying);
        Right = Guard.Defined(right);
        Strike = strike;
        Style = Guard.Defined(style);
        ExpiryDate = expiryDate;
        Settlement = Guard.Defined(settlement);
    }

    /// <inheritdoc />
    public override AssetClass AssetClass
        => AssetClass.Option;

    /// <summary>Underlying instrument.</summary>
    public InstrumentId Underlying { get; }

    /// <summary>Call or put.</summary>
    public OptionRight Right { get; }

    /// <summary>Strike, in the price convention of the underlying.</summary>
    public Price Strike { get; }

    /// <summary>European or American.</summary>
    public ExerciseStyle Style { get; }

    /// <summary>Expiry date.</summary>
    public DateOnly ExpiryDate { get; }

    /// <summary>Cash or physical settlement.</summary>
    public SettlementMethod Settlement { get; }
}
