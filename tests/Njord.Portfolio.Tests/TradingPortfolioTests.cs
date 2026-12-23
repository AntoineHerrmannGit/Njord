using Njord.Domain.Calendars;
using Njord.Domain.Currencies;
using Njord.Domain.Instruments;
using Njord.Domain.Numerics;
using static Njord.Portfolio.Tests.PortfolioFixture;

namespace Njord.Portfolio.Tests;

public sealed class TradingPortfolioTests
{
    private readonly PortfolioFixture _fixture = new();

    [Fact]
    public void Share_is_paid_in_full_and_its_profit_is_realized_at_the_average_cost()
    {
        _fixture.Buy(Share, 100m, 10m, fees: 1m);
        _fixture.Buy(Share, 100m, 14m, fees: 1m);
        _fixture.Sell(Share, 50m, 20m, fees: 1m);
        _fixture.Mark(Share, 15m);

        var position = _fixture.Portfolio.PositionOn(Share);
        Assert.Equal((12m, 400m, 450m, 3m, 847m), (position.AverageCost, position.RealizedPnl, position.UnrealizedPnl, position.Fees, position.TotalPnl));
        Assert.Equal(100_000m - 1_000m - 1_400m + 1_000m - 3m, _fixture.CashIn(Usd));
        Assert.Equal(100_847m, _fixture.Total);
    }

    [Fact]
    public void Sale_beyond_the_position_opens_a_short_one()
    {
        _fixture.Buy(Share, 100m, 10m);
        _fixture.Sell(Share, 300m, 12m);
        Assert.Equal((Quantity.FromDecimal(-200m), 200m, 12m), StateOf(Share));

        _fixture.Buy(Share, 200m, 9m);
        Assert.Equal((Quantity.Zero, 800m, 0m), StateOf(Share));
        Assert.Equal(100_800m, _fixture.Total);
    }

    [Fact]
    public void Future_only_moves_the_cash_by_its_gains_and_losses()
    {
        _fixture.Buy(Future, 2m, 6_000m);
        _fixture.Mark(Future, 6_010m);
        Assert.Equal((100_000m, 101_000m), (_fixture.CashIn(Usd), _fixture.Total));

        _fixture.Sell(Future, 1m, 5_990m);
        Assert.Equal((99_500m, 99_000m), (_fixture.CashIn(Usd), _fixture.Total));
    }

    [Fact]
    public void Future_pays_its_gains_every_day_and_never_twice()
    {
        _fixture.Buy(Future, 2m, 6_000m);
        _fixture.Mark(Future, 6_010m);
        _fixture.Portfolio.SettleFutures(TradingCalendarId.Continuous);
        _fixture.Portfolio.SettleFutures(TradingCalendarId.Continuous);
        Assert.Equal((101_000m, 101_000m), (_fixture.CashIn(Usd), _fixture.Total));

        // Half is sold lower: the cash gives back what it received above this price.
        _fixture.Sell(Future, 1m, 6_004m);
        Assert.Equal((100_700m, 100_400m), (_fixture.CashIn(Usd), _fixture.Total));

        _fixture.Portfolio.SettleFutures(TradingCalendarId.Continuous);
        Assert.Equal((100_400m, 100_400m), (_fixture.CashIn(Usd), _fixture.Total));

        // The rest is closed, and the other side opened.
        _fixture.Sell(Future, 2m, 6_002m);
        Assert.Equal((100_300m, 100_300m), (_fixture.CashIn(Usd), _fixture.Total));
        Assert.Equal((300m, 0m), (_fixture.Portfolio.PositionOn(Future).RealizedPnl, _fixture.Portfolio.PositionOn(Future).SettledPnl));
    }

    [Fact]
    public void Option_is_worth_its_price_times_its_multiplier()
    {
        _fixture.Sell(Option, 3m, 2.5m);
        _fixture.Mark(Option, 1m);

        Assert.Equal((100_750m, 100_450m), (_fixture.CashIn(Usd), _fixture.Total));
    }

    [Fact]
    public void Currency_pair_exchanges_two_currencies()
    {
        _fixture.Buy(EurUsd, 10_000m, 1.10m, fees: 2m);
        Assert.Equal((10_000m, 88_998m, 99_998m), (_fixture.CashIn(Eur), _fixture.CashIn(Usd), _fixture.Total));

        _fixture.Mark(EurUsd, 1.20m);
        Assert.Equal(100_998m, _fixture.Total);
        Assert.Equal(1_000m, _fixture.Portfolio.PositionOn(EurUsd).UnrealizedPnl);
    }

    [Fact]
    public void Share_in_pence_is_settled_in_pounds_and_needs_a_rate_to_be_valued()
    {
        _fixture.Buy(London, 100m, 500m, fees: 100m);
        Assert.Equal((-501m, 5m), (_fixture.CashIn(Gbp), _fixture.Portfolio.PositionOn(London).AverageCost * 0.01m));
        Assert.Equal([Gbp], _fixture.Portfolio.Value().MissingRates);

        _fixture.Portfolio.SetRate(new ExchangeRate(Usd, Gbp, 0.5m));
        _fixture.Portfolio.SetRate(new ExchangeRate(Gbp, Usd, 1.25m));
        _fixture.Mark(London, 600m);

        Assert.Equal(100_000m + ((600m - 501m) * 1.25m), _fixture.Total);
    }

    [Fact]
    public void Positions_list_what_was_traded_and_an_unknown_instrument_is_a_bug()
    {
        _fixture.Buy(Share, 1m, 10m);
        _fixture.Sell(Share, 1m, 11m);
        _fixture.Mark(Future, 1m);
        _fixture.Portfolio.Mark(Share, Price.Undefined);

        Assert.Equal(Share, Assert.Single(_fixture.Portfolio.Positions).Instrument);
        Assert.Throws<ArgumentException>(() => _fixture.Portfolio.PositionOn(new InstrumentId(99)));
    }

    private (Quantity Quantity, decimal RealizedPnl, decimal AverageCost) StateOf(InstrumentId instrument)
    {
        var position = _fixture.Portfolio.PositionOn(instrument);
        return (position.Quantity, position.RealizedPnl, position.AverageCost);
    }
}
