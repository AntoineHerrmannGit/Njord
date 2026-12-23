namespace Njord.Domain.Trading;

/// <summary>Buy or sell. A sale beyond the position held opens a short position.</summary>
public enum OrderSide
{
    /// <summary>Buy.</summary>
    Buy = 1,

    /// <summary>Sell.</summary>
    Sell = 2,
}
