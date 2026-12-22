using Njord.Domain.Instruments;

namespace Njord.Domain.Tests.Instruments;

public sealed class NjordChainTests
{
    [Theory]
    [InlineData("FUT:ES", NjordSymbolClass.Future, "ES")]
    [InlineData("FUT:6E", NjordSymbolClass.Future, "6E")]
    [InlineData("OPT:SPXW", NjordSymbolClass.Option, "SPXW")]
    [InlineData("OPT:AAPL.US", NjordSymbolClass.Option, "AAPL.US")]
    [InlineData("OPT:AAPL1.US", NjordSymbolClass.Option, "AAPL1.US")]
    public void Family_of_futures_or_options_is_read(string text, NjordSymbolClass symbolClass, string root)
    {
        var chain = NjordChain.Parse(text);

        Assert.Equal(symbolClass, chain.Class);
        Assert.Equal(root, chain.Root);
        Assert.Equal(text, chain.ToString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ES")]
    [InlineData("EQ:AAPL.US")]
    [InlineData("IDX:SPX")]
    [InlineData("FUT:ES.2027-03")]
    [InlineData("FUT:E-S")]
    [InlineData("OPT:spxw")]
    [InlineData("OPT:SPXW.2026-12-18.C.6000")]
    public void Anything_but_a_family_is_refused(string? text)
    {
        Assert.False(NjordChain.TryParse(text, out var chain));
        Assert.Null(chain);
    }

    [Fact]
    public void Parse_says_what_a_family_looks_like()
    {
        var exception = Assert.Throws<ArgumentException>(() => NjordChain.Parse("ES"));

        Assert.Contains("FUT:ES", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Family_contains_its_contracts_only()
    {
        var spxw = NjordChain.Parse("OPT:SPXW");

        Assert.True(spxw.Contains(NjordSymbol.Parse("OPT:SPXW.2026-12-18.C.6000")));
        Assert.False(spxw.Contains(NjordSymbol.Parse("OPT:SPX.2026-12-18.C.6000")));
        Assert.True(NjordChain.Parse("FUT:ES").Contains(NjordSymbol.Parse("FUT:ES.2027-03")));
        Assert.False(NjordChain.Parse("FUT:E").Contains(NjordSymbol.Parse("FUT:ES.2027-03")));
    }
}
