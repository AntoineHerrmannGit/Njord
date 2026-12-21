using Njord.Domain.Instruments;

namespace Njord.Domain.Tests.Instruments;

public sealed class NjordSymbolTests
{
    [Theory]
    [InlineData("IDX:SPX", NjordSymbolClass.Index)]
    [InlineData("IDX:STOXX50E", NjordSymbolClass.Index)]
    [InlineData("EQ:AAPL.US", NjordSymbolClass.Equity)]
    [InlineData("EQ:BRK-B.US", NjordSymbolClass.Equity)]
    [InlineData("EQ:MC.FR", NjordSymbolClass.Equity)]
    [InlineData("ETF:SPY.US", NjordSymbolClass.Etf)]
    [InlineData("FX:EURUSD", NjordSymbolClass.Fx)]
    [InlineData("FUT:ES.2027-03", NjordSymbolClass.Future)]
    [InlineData("OPT:SPX.2026-12-18.C.6000", NjordSymbolClass.Option)]
    [InlineData("OPT:AAPL.US.2026-12-18.P.252.5", NjordSymbolClass.Option)]
    [InlineData("OPT:SPXW.2026-12-18.C.6000", NjordSymbolClass.Option)]
    [InlineData("OPT:AAPL1.US.2026-12-18.C.250", NjordSymbolClass.Option)]
    public void Symbol_of_each_class_is_read(string text, NjordSymbolClass symbolClass)
    {
        var symbol = NjordSymbol.Parse(text);

        Assert.Equal(symbolClass, symbol.Class);
        Assert.Equal(text, symbol.ToString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("SPX")]
    [InlineData("I:SPX")]
    [InlineData("idx:spx")]
    [InlineData("IDX:")]
    [InlineData("IDX:^GSPC")]
    [InlineData("EQ:AAPL")]
    [InlineData("EQ:AAPL.USA")]
    [InlineData("EQ:AAPL.us")]
    [InlineData("EQ:-AAPL.US")]
    [InlineData("FX:EUREUR")]
    [InlineData("FX:EUR/USD")]
    [InlineData("FUT:ES.2027-13")]
    [InlineData("FUT:ESH27")]
    [InlineData("OPT:SPX.2026-12-18.X.6000")]
    [InlineData("OPT:SPX.2026-12-18.C.6000.0")]
    [InlineData("OPT:SPX.2026-12-18.C.06000")]
    [InlineData("OPT:SPX.2026-12-18.C.0")]
    [InlineData("OPT:SPX.2026-12-18.C")]
    [InlineData("OPT:2026-12-18.C.6000")]
    public void Anything_but_the_single_spelling_is_refused(string? text)
    {
        Assert.False(NjordSymbol.TryParse(text, out var symbol));
        Assert.Null(symbol);
    }

    [Fact]
    public void Parse_says_what_a_symbol_looks_like()
    {
        var exception = Assert.Throws<ArgumentException>(() => NjordSymbol.Parse("SPY"));

        Assert.Contains("ETF:SPY.US", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Symbol_is_an_identifier_of_the_njord_scheme()
    {
        var identifier = NjordSymbol.Parse("IDX:SPX").ToIdentifier();

        Assert.Equal(IdentifierScheme.Njord, identifier.Scheme);
        Assert.Equal("IDX:SPX", identifier.Value);
    }
}
