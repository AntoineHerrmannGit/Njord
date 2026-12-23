using Njord.Domain.Calendars;
using Njord.Domain.Chains;
using Njord.Domain.Instruments;
using Njord.Domain.Instruments.Terms;
using Njord.Domain.Numerics;
using Njord.Domain.Trading;
using Njord.Portfolio.Derivatives;
using static Njord.Portfolio.Tests.PortfolioFixture;

namespace Njord.Portfolio.Tests.Derivatives;

public sealed class FutureRollerTests
{
    private static readonly DateOnly _lastDay = new(2027, 3, 19);

    private readonly PortfolioFixture _fixture = new();
    private readonly FutureRoller _roller;

    public FutureRollerTests()
    {
        var chain = new FutureChain([Contract(Future, 3, _lastDay), Contract(NextFuture, 6, new DateOnly(2027, 6, 18))]);
        var calendar = new TradingCalendar(
            "X", "UTC", WeeklySchedule.Weekdays(DaySchedule.OneSession(new TimeOnly(9, 0), new TimeOnly(17, 0))), []);
        var schedule = RollSchedule.Build(
            chain, MonthCycle.Quarterly, new DaysBeforeExpiryRoll(1, calendar), ContractActivityTable.Empty, new DateOnly(2027, 1, 4));
        _roller = new FutureRoller(_fixture.Portfolio, _fixture.Orders, schedule);
    }

    [Theory]
    [InlineData(OrderSide.Buy)]
    [InlineData(OrderSide.Sell)]
    public void Position_moves_to_the_next_contract_on_the_roll_date_and_only_once(OrderSide side)
    {
        Hold(side);
        var stop = _fixture.Orders.Submit(OrderRequest.Stop(Future, OrderSide.Sell, Quantity.FromDecimal(2m), Price.FromDecimal(1m), TimeInForce.GoodTillCancelled));
        var ordersBefore = _fixture.Orders.Count;

        _roller.RollOn(_lastDay.AddDays(-2));
        Assert.Equal(ordersBefore, _fixture.Orders.Count);

        _roller.RollOn(_lastDay.AddDays(-1));
        _roller.RollOn(_lastDay);
        Assert.Equal(ordersBefore + 2, _fixture.Orders.Count);
        Assert.Equal(OrderStatus.Cancelled, _fixture.Orders[stop].Status);

        Fill(new OrderId(ordersBefore + 1), 6_010m);
        Fill(new OrderId(ordersBefore + 2), 6_050m);
        _roller.RollOn(_lastDay);

        var sign = side == OrderSide.Buy ? 1m : -1m;
        Assert.False(_fixture.Portfolio.PositionOn(Future).IsOpen);
        Assert.Equal(Quantity.FromDecimal(2m * sign), _fixture.Portfolio.PositionOn(NextFuture).Quantity);
        Assert.Equal(100_000m + (1_000m * sign), _fixture.Total);
        Assert.Equal(ordersBefore + 2, _fixture.Orders.Count);
    }

    private static Instrument Contract(InstrumentId id, int month, DateOnly lastDay)
        => Define(id, new FutureTerms("ES", new ContractMonth(2027, month), lastDay, SettlementMethod.Cash, null));

    private void Hold(OrderSide side)
    {
        if (side == OrderSide.Buy)
        {
            _fixture.Buy(Future, 2m, 6_000m);
        }
        else
        {
            _fixture.Sell(Future, 2m, 6_000m);
        }
    }

    private void Fill(OrderId id, decimal price)
    {
        _fixture.Orders.Accept(id);
        _fixture.Orders.Fill(id, Quantity.FromDecimal(2m), Price.FromDecimal(price), 0m);
    }
}
