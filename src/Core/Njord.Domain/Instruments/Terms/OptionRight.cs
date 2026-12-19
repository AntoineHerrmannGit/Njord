namespace Njord.Domain.Instruments.Terms;

/// <summary>Right given by an option.</summary>
public enum OptionRight
{
    /// <summary>Not set.</summary>
    None = 0,

    /// <summary>Right to buy the underlying.</summary>
    Call = 1,

    /// <summary>Right to sell the underlying.</summary>
    Put = 2,
}
