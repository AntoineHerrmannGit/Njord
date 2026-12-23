using Njord.Domain.Numerics;

namespace Njord.Execution.Simulation;

/// <summary>What a piece of market data does to an order: nothing, start its stop, fill it, or both.</summary>
public readonly record struct FillDecision
{
    private FillDecision(bool triggers, Price price, FillMoment moment)
    {
        Triggers = triggers;
        Price = price;
        Moment = moment;
    }

    /// <summary>The data does nothing to the order.</summary>
    public static FillDecision None
        => new(false, Price.Undefined, FillMoment.Open);

    /// <summary>True when the market reached the stop price of the order, for the first time.</summary>
    public bool Triggers { get; }

    /// <summary>Price of the fill; <see cref="Price.Undefined"/> without fill.</summary>
    public Price Price { get; }

    /// <summary>When it happens inside a bar; <see cref="FillMoment.Open"/> for a trade or a quote.</summary>
    public FillMoment Moment { get; }

    /// <summary>True when the order can be filled.</summary>
    public bool Fills
        => Price.IsDefined;

    /// <summary>The order is filled at <paramref name="price"/>, once its stop is reached when <paramref name="triggers"/>.</summary>
    public static FillDecision Fill(Price price, FillMoment moment, bool triggers = false)
        => new(triggers, price, moment);

    /// <summary>The stop price is reached, and nothing more: the limit price is not available.</summary>
    public static FillDecision TriggerOnly(FillMoment moment)
        => new(true, Price.Undefined, moment);
}
