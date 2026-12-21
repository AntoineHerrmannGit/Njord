using Njord.Domain.Instruments;

namespace Njord.Connector.Massive.Tests;

public sealed class MassiveSymbolsTests
{
    [Fact]
    public void Shares_of_the_united_states_only_have_a_ticker_with_a_dot_for_their_class()
    {
        Assert.Equal("BRK.B", MassiveSymbols.ShareTicker("BRK-B.US"));
        Assert.Null(MassiveSymbols.ShareTicker("MC.FR"));
        Assert.Equal("EQ:BRK-B.US", MassiveSymbols.ShareSymbol("BRK.B", NjordSymbolClass.Equity)!.Text);
        Assert.Equal("ETF:SPY.US", MassiveSymbols.ShareSymbol("SPY", NjordSymbolClass.Etf)!.Text);
        Assert.Null(MassiveSymbols.ShareSymbol("ab/c", NjordSymbolClass.Equity));
    }

    [Fact]
    public void Indices_and_currencies_have_a_prefix()
    {
        Assert.Equal("I:SPX", MassiveSymbols.IndexTicker("SPX"));
        Assert.Equal("C:EURUSD", MassiveSymbols.CurrencyTicker("EURUSD"));
    }

    [Theory]
    [InlineData("ES", "ESZ6", "2026-12-18", "FUT:ES.2026-12")]
    [InlineData("CL", "CLF7", "2026-12-17", "FUT:CL.2027-01")]
    [InlineData("ES", "ESH36", "2036-03-21", "FUT:ES.2036-03")]
    public void Year_of_a_future_is_completed_from_its_last_trading_day(string product, string ticker, string lastTradingDay, string symbol)
    {
        var found = MassiveSymbols.FutureSymbol(product, ticker, DateOnly.Parse(lastTradingDay, System.Globalization.CultureInfo.InvariantCulture));

        Assert.Equal(symbol, found!.Text);
    }

    [Theory]
    [InlineData("ES", "NQZ6")]
    [InlineData("ES", "ESA6")]
    [InlineData("ES", "ESZ")]
    [InlineData("ES", "ESZX")]
    public void Future_ticker_that_does_not_read_has_no_symbol(string product, string ticker)
    {
        Assert.Null(MassiveSymbols.FutureSymbol(product, ticker, new DateOnly(2026, 12, 18)));
    }

    [Fact]
    public void Future_ticker_carries_the_month_code_and_the_last_digit_of_the_year()
    {
        Assert.Equal("ESZ6", MassiveSymbols.FutureTicker("ES", 2026, 12));
        Assert.Equal("CLF7", MassiveSymbols.FutureTicker("CL", 2027, 1));
    }

    [Fact]
    public void Option_ticker_carries_the_root_the_expiry_the_right_and_the_strike_in_thousandths()
    {
        Assert.Equal("O:SPXW261218C06000000", MassiveSymbols.OptionTicker("SPXW", new DateOnly(2026, 12, 18), true, 6000m));
        Assert.Equal("O:AAPL261218P00252500", MassiveSymbols.OptionTicker("AAPL", new DateOnly(2026, 12, 18), false, 252.5m));
        Assert.Equal("SPXW", MassiveSymbols.RootOfOptionTicker("O:SPXW261218C06000000"));
        Assert.Equal("AAPL1", MassiveSymbols.RootOfOptionTicker("O:AAPL1261218C00250000"));
        Assert.Null(MassiveSymbols.RootOfOptionTicker("AAPL"));
    }

    [Fact]
    public void Option_root_of_an_index_has_no_country_and_one_of_a_share_has_its_country()
    {
        Assert.Equal("SPXW", MassiveSymbols.OptionRoot("SPXW"));
        Assert.Equal("AAPL", MassiveSymbols.OptionRoot("AAPL.US"));
        Assert.Null(MassiveSymbols.OptionRoot("MC.FR"));
        Assert.Equal("OPT:SPXW.2026-12-18.C.6000", MassiveSymbols.OptionSymbol("SPXW", true, new DateOnly(2026, 12, 18), true, 6000.000m)!.Text);
        Assert.Equal("OPT:AAPL.US.2026-12-18.P.252.5", MassiveSymbols.OptionSymbol("AAPL", false, new DateOnly(2026, 12, 18), false, 252.50m)!.Text);
    }

    [Fact]
    public void Symbols_are_taken_apart()
    {
        Assert.Equal(new FutureCode("ES", 2027, 3), FutureCode.Of(NjordSymbol.Parse("FUT:ES.2027-03")));
        Assert.Equal(new OptionCode("AAPL.US", new DateOnly(2026, 12, 18), false, 252.5m), OptionCode.Of(NjordSymbol.Parse("OPT:AAPL.US.2026-12-18.P.252.5")));
    }
}
