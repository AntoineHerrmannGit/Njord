using System.Globalization;
using Njord.Domain.Instruments;
using Njord.Domain.Numerics;
using Njord.Domain.Trading;
using Njord.Strategies.Parameters;

namespace Njord.Strategies.Tests.Parameters;

public sealed class StrategyDefinitionTests
{
    private readonly StrategyDefinition _definition = StrategyDefinition.TryRead(typeof(EveryParameterStrategy), out _)!;

    [Fact]
    public void Parameters_are_described_with_their_defaults()
    {
        var described = _definition.Parameters.Select(parameter => $"{parameter.Name}={parameter.Default ?? "-"}");

        Assert.Equal(
            [
                "symbol=-", "fast=20", "slow=50", "threshold=0.5", "share=0.1", "isShortAllowed=false", "comment=-",
                "side=Buy", "delay=00:05:00", "limit=10.5", "size=100",
            ],
            described);
        Assert.Equal("The share followed.", _definition.Parameters[0].Description);
        Assert.Equal((true, false), (_definition.Parameters[0].IsRequired, _definition.Parameters[6].IsRequired));
        Assert.Equal((2d, 100d), (_definition.Parameters[1].Minimum, _definition.Parameters[1].Maximum));
    }

    [Fact]
    public void Values_given_are_read_whatever_the_culture_and_the_others_keep_their_default()
    {
        var culture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            var strategy = (EveryParameterStrategy)Create(
                ("symbol", "EQ:AAPL.US"), ("fast", "10"), ("threshold", "1.5e-3"), ("share", "0.25"), ("isShortAllowed", "true"),
                ("comment", ""), ("side", "sell"), ("delay", "01:00:00"), ("limit", "99.5"), ("size", "7"))!;

            Assert.Equal((NjordSymbol.Parse("EQ:AAPL.US"), 10, 50L), (strategy.Symbol, strategy.Fast, strategy.Slow));
            Assert.Equal((0.0015, 0.25m, true, ""), (strategy.Threshold, strategy.Share, strategy.IsShortAllowed, strategy.Comment));
            Assert.Equal((OrderSide.Sell, TimeSpan.FromHours(1)), (strategy.Side, strategy.Delay));
            Assert.Equal((Price.FromDecimal(99.5m), Quantity.FromDecimal(7m)), (strategy.Limit, strategy.Size));
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [Theory]
    [InlineData("fast", "ten", "fast must be a whole number, not 'ten'.")]
    [InlineData("fast", "1", "fast must be at least 2, not 1.")]
    [InlineData("fast", "101", "fast must be at most 100, not 101.")]
    [InlineData("share", "0,5", "share must be a number, not '0,5'.")]
    [InlineData("threshold", "NaN", "threshold must be a number, not 'NaN'.")]
    [InlineData("side", "2", "side must be one of Buy, Sell, not '2'.")]
    [InlineData("delay", "soon", "delay must be a duration such as 00:30:00, not 'soon'.")]
    [InlineData("symbol", "AAPL", "symbol must be a Njord symbol such as EQ:AAPL.US, not 'AAPL'.")]
    [InlineData("limit", "1000.01", "limit must be at most 1000, not 1000.01.")]
    [InlineData("fast", "60", "fast must be below slow.")]
    public void Wrong_value_is_refused_with_its_reason(string name, string value, string reason)
    {
        var values = new Dictionary<string, string> { ["symbol"] = "EQ:AAPL.US", [name] = value };

        Assert.Null(_definition.TryCreate(values, out var problems));

        Assert.Equal([reason], problems);
    }

    [Fact]
    public void Every_problem_is_told_at_once()
    {
        Assert.Null(_definition.TryCreate(new Dictionary<string, string> { ["fats"] = "3", ["slow"] = "1" }, out var problems));

        Assert.Equal(3, problems.Count);
        Assert.StartsWith("EveryParameterStrategy has no parameter fats; it has: symbol, fast,", problems[0], StringComparison.Ordinal);
        Assert.Equal(["symbol must be given.", "slow must be at least 2, not 1."], problems.Skip(1));
    }

    [Fact]
    public void Mistakes_of_the_author_are_all_told()
    {
        Assert.Null(StrategyDefinition.TryRead(typeof(WrongDeclarationStrategy), out var problems));

        Assert.Equal(
            [
                "Forgotten is required but is not a parameter: nothing would set it.",
                "The parameter ReadOnly must be a public property with { get; init; }.",
                "The parameter Date cannot be of the type DateTime.",
                "The parameter Text is not a number: it cannot have bounds.",
                "The parameter Reversed has a minimum above its maximum.",
                "The default value is wrong: lowDefault must be at least 5, not 4.",
                "The parameter Hidden must be a public property with { get; init; }.",
            ],
            problems);
    }

    [Theory]
    [InlineData(typeof(string), "derives from Strategy")]
    [InlineData(typeof(Strategy), "derives from Strategy")]
    [InlineData(typeof(FailingStrategy), "No disk.")]
    public void Class_that_is_not_a_strategy_or_cannot_be_created_is_refused(Type type, string reason)
    {
        Assert.Null(StrategyDefinition.TryRead(type, out var problems));

        Assert.Contains(reason, Assert.Single(problems), StringComparison.Ordinal);
    }

    private Strategy? Create(params (string Name, string Value)[] values)
        => _definition.TryCreate(values.ToDictionary(value => value.Name, value => value.Value), out _);
}
