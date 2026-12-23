using Njord.Domain.CorporateActions;
using Njord.Domain.Currencies;
using Njord.Domain.Numerics;
using Njord.Domain.Trading;
using Njord.Portfolio.Derivatives;
using static Njord.Portfolio.Tests.PortfolioFixture;

namespace Njord.Portfolio.Tests;

public sealed class CorporateActionProcessorTests
{
    private static readonly DateOnly _exDate = new(2026, 12, 22);
    private static readonly DateOnly _payment = new(2026, 12, 30);

    private readonly PortfolioFixture _fixture = new();
    private readonly CorporateActionProcessor _processor;

    public CorporateActionProcessorTests()
        => _processor = new CorporateActionProcessor(_fixture.Portfolio, _fixture.Orders, _fixture.Derivatives());

    [Theory]
    [InlineData(100)]
    [InlineData(-100)]
    public void Split_changes_the_shares_and_not_the_value(int held)
    {
        Hold(held, 400m);

        _processor.Process(new Split(Share, _exDate, Now, new ShareRatio(4, 1)));

        var position = _fixture.Portfolio.PositionOn(Share);
        Assert.Equal((Quantity.FromDecimal(4 * held), 100m, 0m), (position.Quantity, position.AverageCost, position.TotalPnl));
        Assert.Equal(100_000m, _fixture.Total);
    }

    [Fact]
    public void Fraction_of_a_share_is_paid_in_cash()
    {
        Hold(105, 10m);
        _fixture.Mark(Share, 12m);

        _processor.Process(new Split(Share, _exDate, Now, new ShareRatio(1, 10)));

        var position = _fixture.Portfolio.PositionOn(Share);
        Assert.Equal((Quantity.FromDecimal(10m), 100m, 10m), (position.Quantity, position.AverageCost, position.RealizedPnl));
        Assert.Equal((100_000m - 1_050m + 60m, 100_210m), (_fixture.CashIn(Usd), _fixture.Total));
    }

    [Theory]
    [InlineData(100, 50)]
    [InlineData(-100, -50)]
    public void Dividend_is_earned_on_the_ex_date_and_paid_later(int held, int amount)
    {
        Hold(held, 10m);

        _processor.Process(new CashDividend(Share, _exDate, Now, new Money(0.5m, Usd), _payment));
        _fixture.Mark(Share, 9.5m);
        Assert.Equal(100_000m, _fixture.Total);
        Assert.Equal((decimal)amount, _fixture.Portfolio.PositionOn(Share).Income);

        var cash = _fixture.CashIn(Usd);
        _fixture.Portfolio.PayUntil(_payment.AddDays(-1));
        Assert.Equal(cash, _fixture.CashIn(Usd));

        _fixture.Portfolio.PayUntil(_payment);
        Assert.Equal((cash + amount, 100_000m), (_fixture.CashIn(Usd), _fixture.Total));
        Assert.Empty(_fixture.Portfolio.PendingPayments);
    }

    [Fact]
    public void Spin_off_gives_shares_that_need_a_first_price()
    {
        Hold(90, 10m);

        _processor.Process(new SpinOff(Share, _exDate, Now, Daughter, new ShareRatio(1, 3)));
        Assert.Equal([Daughter], _fixture.Portfolio.Value().UnpricedInstruments);

        _fixture.Mark(Share, 8m);
        _fixture.Mark(Daughter, 6m);
        Assert.Equal((Quantity.FromDecimal(30m), 100_000m), (_fixture.Portfolio.PositionOn(Daughter).Quantity, _fixture.Total));
    }

    [Fact]
    public void Open_orders_survive_a_dividend_but_not_a_split()
    {
        var stop = _fixture.Orders.Submit(OrderRequest.Stop(Share, OrderSide.Sell, Quantity.FromDecimal(100m), Price.FromDecimal(390m), TimeInForce.GoodTillCancelled));
        var other = _fixture.Orders.Submit(OrderRequest.Market(Daughter, OrderSide.Buy, Quantity.FromDecimal(1m), TimeInForce.GoodTillCancelled));

        _processor.Process(new CashDividend(Share, _exDate, Now, new Money(0.5m, Usd), _payment));
        Assert.True(_fixture.Orders[stop].IsOpen);

        _processor.Process(new Split(Share, _exDate, Now, new ShareRatio(4, 1)));
        Assert.Equal((OrderStatus.Cancelled, true), (_fixture.Orders[stop].Status, _fixture.Orders[other].IsOpen));
        Assert.False(_fixture.Portfolio.PositionOn(Share).IsOpen);
    }

    [Fact]
    public void Split_closes_the_options_on_the_share_at_their_last_price()
    {
        _fixture.Sell(Option, 2m, 3m);
        _fixture.Mark(Option, 2.5m);
        var order = _fixture.Orders.Submit(OrderRequest.Market(Put, OrderSide.Buy, Quantity.FromDecimal(1m), TimeInForce.GoodTillCancelled));

        _processor.Process(new Split(Share, _exDate, Now, new ShareRatio(4, 1)));

        Assert.False(_fixture.Portfolio.PositionOn(Option).IsOpen);
        Assert.Equal(100_100m, _fixture.Total);
        Assert.Equal(["#3 ClosedByAdjustment -2 at 2.5"], _fixture.Events.Lines);
        Assert.Equal(OrderStatus.Cancelled, _fixture.Orders[order].Status);
    }

    [Theory]
    [InlineData(5.3, true)]
    [InlineData(5.6, false)]
    public void Call_sold_is_assigned_before_a_dividend_worth_more_than_its_time_value(double callPrice, bool isAssigned)
    {
        // Given a covered call of strike 10, the share being at 15: a dividend of 0.50 against a time value of 0.30 or 0.60
        _fixture.Buy(Share, 100m, 15m);
        _fixture.Sell(Option, 1m, (decimal)callPrice);

        _processor.Process(new CashDividend(Share, _exDate, Now, new Money(0.5m, Usd), _payment));

        // Then the share is gone before the dividend, or still there and entitled to it
        Assert.Equal(isAssigned, !_fixture.Portfolio.PositionOn(Share).IsOpen);
        Assert.Equal(isAssigned ? 0 : 1, _fixture.Portfolio.PendingPayments.Count);
        Assert.Equal(isAssigned ? ["#3 Assigned -1 at 5, -100 of #1"] : [], _fixture.Events.Lines);
    }

    [Fact]
    public void Assignment_before_dividends_can_be_turned_off()
    {
        _fixture.Mark(Share, 15m);
        _fixture.Sell(Option, 1m, 5m);

        _fixture.Derivatives(new DerivativeSettings { AssignsBeforeDividends = false })
            .AssignBefore(new CashDividend(Share, _exDate, Now, new Money(0.5m, Usd), _payment));

        Assert.True(_fixture.Portfolio.PositionOn(Option).IsOpen);
    }

    private void Hold(int quantity, decimal price)
    {
        if (quantity > 0)
        {
            _fixture.Buy(Share, quantity, price);
        }
        else
        {
            _fixture.Sell(Share, -quantity, price);
        }
    }
}
