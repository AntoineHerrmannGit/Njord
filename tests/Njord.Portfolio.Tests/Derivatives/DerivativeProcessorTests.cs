using Njord.Domain.Instruments;
using Njord.Domain.Instruments.Terms;
using Njord.Domain.Numerics;
using Njord.Domain.Trading;
using Njord.Portfolio.Derivatives;
using static Njord.Portfolio.Tests.PortfolioFixture;

namespace Njord.Portfolio.Tests.Derivatives;

public sealed class DerivativeProcessorTests
{
    private readonly PortfolioFixture _fixture = new();
    private readonly DerivativeProcessor _derivatives;

    public DerivativeProcessorTests()
        => _derivatives = _fixture.Derivatives();

    [Theory]
    [InlineData(3, 2, 200, -2_000)] // Call held: 200 shares bought at the strike.
    [InlineData(3, -2, -200, 2_000)] // Call sold: 200 shares given at the strike.
    [InlineData(7, 2, -200, 2_000)] // Put held.
    [InlineData(7, -2, 200, -2_000)] // Put sold.
    public void Option_in_the_money_delivers_the_share_at_its_strike(int option, int contracts, int shares, int cash)
    {
        var contract = new InstrumentId(option);
        var sharePrice = contract == Option ? 13m : 7m;
        Trade(contract, contracts, 1m);
        var cashBefore = _fixture.CashIn(Usd);
        _fixture.Mark(Share, sharePrice);

        _derivatives.Expire(contract);

        Assert.Equal((Quantity.FromDecimal(shares), sharePrice), StateOf(Share));
        Assert.Equal(cash, _fixture.CashIn(Usd) - cashBefore);
        Assert.Equal(100_000m + (contracts * 200m), _fixture.Total);
        Assert.Equal(contracts * 200m, _fixture.Portfolio.PositionOn(contract).RealizedPnl);
        var kind = contracts > 0 ? "Exercised" : "Assigned";
        Assert.Equal([$"{contract} {kind} {contracts} at 3, {shares} of #1"], _fixture.Events.Lines);
    }

    [Theory]
    [InlineData(10, "ExpiredWorthless", 99_900)]
    [InlineData(10.005, "ExpiredWorthless", 99_900)]
    [InlineData(10.01, "Exercised", 99_900.5)]
    public void Option_is_exercised_from_one_cent_in_the_money(double sharePrice, string kind, double total)
    {
        _fixture.Buy(Option, 1m, 1m);
        _fixture.Mark(Share, (decimal)sharePrice);

        _fixture.Derivatives(new DerivativeSettings { FeePerContract = 0.5m }).Expire(Option);

        Assert.StartsWith($"#3 {kind} 1", Assert.Single(_fixture.Events.Lines), StringComparison.Ordinal);
        Assert.Equal((decimal)total, _fixture.Total);
    }

    [Fact]
    public void Index_option_is_paid_in_cash_at_the_level_of_the_index()
    {
        _fixture.Buy(IndexCall, 1m, 20m);
        Assert.Throws<InvalidOperationException>(() => _derivatives.Expire(IndexCall));
        _fixture.Mark(StockIndex, 6_050m);

        _derivatives.Expire(IndexCall);

        Assert.Equal((103_000m, 103_000m), (_fixture.CashIn(Usd), _fixture.Total));
        Assert.Equal(["#8 SettledInCash 1 at 50"], _fixture.Events.Lines);
    }

    [Fact]
    public void Future_ends_at_its_last_price_and_a_commodity_is_never_delivered()
    {
        _fixture.Buy(Future, 1m, 6_000m);
        _fixture.Mark(Future, 6_010m);
        _fixture.Sell(Crude, 1m, 60m);
        _fixture.Mark(Crude, 59m);
        var order = _fixture.Orders.Submit(OrderRequest.Market(Future, OrderSide.Sell, Quantity.FromDecimal(1m), TimeInForce.GoodTillCancelled));

        _derivatives.Expire(Future);
        _derivatives.Expire(Crude);
        _derivatives.Expire(Option);

        Assert.Equal((101_500m, 101_500m), (_fixture.CashIn(Usd), _fixture.Total));
        Assert.Equal(["#2 SettledInCash 1 at 6010", "#9 ClosedBeforeDelivery -1 at 59"], _fixture.Events.Lines);
        Assert.Equal(OrderStatus.Cancelled, _fixture.Orders[order].Status);
        Assert.Throws<ArgumentException>(() => _derivatives.Expire(Share));
    }

    [Fact]
    public void American_option_held_can_be_exercised_early_and_loses_its_time_value()
    {
        _fixture.Buy(Option, 3m, 4m);
        Assert.Equal(ExerciseRejection.NoUnderlyingPrice, Exercise(Option, 1m));
        _fixture.Mark(Share, 9m);
        Assert.Equal(ExerciseRejection.OutOfTheMoney, Exercise(Option, 1m));
        _fixture.Mark(Share, 13m);

        Assert.Equal(ExerciseRejection.None, Exercise(Option, 1m));

        Assert.Equal((Quantity.FromDecimal(100m), 13m), StateOf(Share));
        Assert.Equal((Quantity.FromDecimal(2m), 4m), StateOf(Option));
        Assert.Equal(99_900m, _fixture.Total);
    }

    [Fact]
    public void Exercise_that_is_not_possible_is_refused()
    {
        _fixture.Mark(Share, 13m);
        _fixture.Mark(StockIndex, 6_050m);
        _fixture.Buy(IndexCall, 1m, 20m);
        _fixture.Sell(Option, 1m, 3m);

        Assert.Equal(ExerciseRejection.NotAnOption, Exercise(Future, 1m));
        Assert.Equal(ExerciseRejection.OnlyAtExpiry, Exercise(IndexCall, 1m));
        Assert.Equal(ExerciseRejection.NotHeld, Exercise(Option, 1m));
        Assert.Equal(ExerciseRejection.NotHeld, Exercise(Put, 0m));
        Assert.Empty(_fixture.Events.Lines);
    }

    [Theory]
    [InlineData(20)] // Not traded in the session.
    [InlineData(5)] // Traded in pounds.
    public void Option_that_could_not_deliver_is_refused_at_the_start(int underlying)
    {
        var option = Define(Option, OptionOn(new InstrumentId(underlying), OptionRight.Call, 10m, ExerciseStyle.American, SettlementMethod.Physical));

        Assert.Throws<ArgumentException>(
            () => new DerivativeProcessor(_fixture.Portfolio, _fixture.Orders, [option], _fixture.Events, new DerivativeSettings()));
    }

    private ExerciseRejection Exercise(InstrumentId contract, decimal quantity)
        => _derivatives.Exercise(contract, Quantity.FromDecimal(quantity));

    private void Trade(InstrumentId instrument, int quantity, decimal price)
    {
        if (quantity > 0)
        {
            _fixture.Buy(instrument, quantity, price);
        }
        else
        {
            _fixture.Sell(instrument, -quantity, price);
        }
    }

    private (Quantity Quantity, decimal AverageCost) StateOf(InstrumentId instrument)
    {
        var position = _fixture.Portfolio.PositionOn(instrument);
        return (position.Quantity, position.AverageCost);
    }
}
