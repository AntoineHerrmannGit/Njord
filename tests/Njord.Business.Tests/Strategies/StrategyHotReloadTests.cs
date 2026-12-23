using Microsoft.Extensions.DependencyInjection;
using Njord.Scripting;
using Njord.Strategies.Compilation;

namespace Njord.Business.Tests.Strategies;

/// <summary>An author writes, corrects and changes a strategy without restarting the application (STRAT-01).</summary>
public sealed class StrategyHotReloadTests
{
    private const string Draft = """
        public sealed class Dip : ComposedStrategy
        {
            [Parameter]
            public double Entry { get; init; } = 100;

            protected override void Compose(StrategyBuilder strategy)
                => strategy
                    .BuyWhen(new CrossesBelow(Measure.Of(BarInput.Close), Entri))
                    .Trade(new FixedQuantity(Quantity.FromDecimal(10)));
        }
        """;

    [Fact]
    public void Strategy_is_corrected_traded_then_changed_without_restarting()
    {
        // Given a strategy with a spelling mistake
        using var services = new ServiceCollection().AddStrategyCompiler().BuildServiceProvider();
        var compiler = services.GetRequiredService<IStrategyCompiler>();

        // When its author compiles it, then the mistake is shown at its line
        var draft = Compile(compiler, Draft);
        Assert.Null(draft.Strategies);
        Assert.StartsWith("Dip.cs(8,67): error CS0103", draft.Problems[0].ToString(), StringComparison.Ordinal);

        // When it is corrected, then it trades
        var corrected = Draft.Replace("Entri", "Entry", StringComparison.Ordinal);
        using var first = Compile(compiler, corrected).Strategies!;
        var session = SessionOf(first);
        session.Play(101m, 99m);
        Assert.Contains("Buy 10 at 99", session.Journal);

        // When it is changed, then a new session trades the new version while the first goes on with its own
        using var second = Compile(compiler, corrected.Replace("FromDecimal(10)", "FromDecimal(25)", StringComparison.Ordinal)).Strategies!;
        var next = SessionOf(second);
        next.Play(101m, 99m);
        Assert.Contains("Buy 25 at 99", next.Journal);
        Assert.Equal(10m, session.PositionOn(session.Instruments[0].Id).Quantity.ToDecimal());
    }

    private static StrategyCompilation Compile(IStrategyCompiler compiler, string text)
        => compiler.Compile("Dip", [new StrategySource("Dip.cs", text)], CancellationToken.None);

    private static PaperSession SessionOf(ILoadedStrategies strategies)
        => new(strategies.Definitions[0].TryCreate(new Dictionary<string, string>(), out _)!);
}
