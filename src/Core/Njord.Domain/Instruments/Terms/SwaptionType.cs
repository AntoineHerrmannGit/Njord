namespace Njord.Domain.Instruments.Terms;

/// <summary>Swap a swaption gives the right to enter.</summary>
public enum SwaptionType
{
    /// <summary>Not set.</summary>
    None = 0,

    /// <summary>Pay fixed, receive floating.</summary>
    Payer = 1,

    /// <summary>Receive fixed, pay floating.</summary>
    Receiver = 2,
}
