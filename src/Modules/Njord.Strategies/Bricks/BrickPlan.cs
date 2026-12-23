using Njord.Domain.MarketData;
using Njord.Strategies.Bricks.Conditions;
using Njord.Strategies.Bricks.Distances;
using Njord.Strategies.Bricks.Sizes;

namespace Njord.Strategies.Bricks;

/// <summary>The bricks of one instrument, each in its role; see <see cref="StrategyBuilder"/>.</summary>
internal sealed record BrickPlan
{
    public required BarPeriod? Period { get; init; }

    public required IReadOnlyList<Condition> BuySignals { get; init; }

    public required IReadOnlyList<Condition> ShortSignals { get; init; }

    public required IReadOnlyList<Condition> Filters { get; init; }

    public required Size Size { get; init; }

    public required IReadOnlyList<Condition> LongExits { get; init; }

    public required IReadOnlyList<Condition> ShortExits { get; init; }

    public required Distance? StopLoss { get; init; }

    public required Distance? TrailingStop { get; init; }

    public required Distance? Target { get; init; }
}
