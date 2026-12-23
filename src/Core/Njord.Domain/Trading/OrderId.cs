namespace Njord.Domain.Trading;

/// <summary>Identity of an order in a session: 1 for the first one, then one more for each.</summary>
/// <param name="Value">Positive number; zero for no order.</param>
public readonly record struct OrderId(long Value)
{
    /// <summary>E.g. <c>order 12</c>.</summary>
    public override string ToString()
        => $"order {Value}";
}
