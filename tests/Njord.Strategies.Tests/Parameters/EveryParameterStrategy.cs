using Njord.Domain.Instruments;
using Njord.Domain.Numerics;
using Njord.Domain.Trading;
using Njord.Strategies.Parameters;

namespace Njord.Strategies.Tests.Parameters;

/// <summary>Declares a parameter of every type.</summary>
public sealed class EveryParameterStrategy : Strategy
{
    [Parameter(Description = "The share followed.")]
    public required NjordSymbol Symbol { get; init; }

    [Parameter(Minimum = 2, Maximum = 100)]
    public int Fast { get; init; } = 20;

    [Parameter(Minimum = 2)]
    public long Slow { get; init; } = 50;

    [Parameter]
    public double Threshold { get; init; } = 0.5;

    [Parameter(Minimum = 0.1)]
    public decimal Share { get; init; } = 0.10m;

    [Parameter]
    public bool IsShortAllowed { get; init; }

    [Parameter]
    public string? Comment { get; init; }

    [Parameter]
    public OrderSide Side { get; init; } = OrderSide.Buy;

    [Parameter]
    public TimeSpan Delay { get; init; } = TimeSpan.FromMinutes(5);

    [Parameter(Maximum = 1000)]
    public Price Limit { get; init; } = Price.FromDecimal(10.5m);

    [Parameter]
    public Quantity Size { get; init; } = Quantity.FromDecimal(100m);

    /// <summary>Not a parameter: its user cannot set it.</summary>
    public int Untouched { get; init; } = 3;

    protected override IEnumerable<string> CheckParameters()
    {
        if (Fast >= Slow)
        {
            yield return "fast must be below slow.";
        }
    }
}
