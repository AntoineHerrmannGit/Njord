using Njord.Domain.Numerics;

namespace Njord.Domain.Trading;

/// <summary>What to change in an order; what is null stays as it is.</summary>
/// <param name="Quantity">New total quantity, what is already filled included.</param>
/// <param name="LimitPrice">New limit price.</param>
/// <param name="StopPrice">New stop price.</param>
public readonly record struct OrderAmendment(Quantity? Quantity = null, Price? LimitPrice = null, Price? StopPrice = null)
{
    /// <summary>The terms of <paramref name="request"/> once changed.</summary>
    public OrderRequest ApplyTo(in OrderRequest request)
    {
        var amended = request;
        if (Quantity is not null)
        {
            amended = amended.WithQuantity(Quantity.Value);
        }

        if (LimitPrice is not null)
        {
            amended = amended.WithLimitPrice(LimitPrice.Value);
        }

        if (StopPrice is not null)
        {
            amended = amended.WithStopPrice(StopPrice.Value);
        }

        return amended;
    }
}
