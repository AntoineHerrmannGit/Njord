using Njord.Domain.Instruments;

namespace Njord.Domain.Tests.Instruments;

public sealed class IdentifierSchemeTests
{
    [Fact]
    public void Standard_schemes_are_predefined()
    {
        Assert.Equal("ISIN", IdentifierScheme.Isin.Name);
        Assert.Equal("FIGI", IdentifierScheme.Figi.Name);
        Assert.Equal("TICKER", IdentifierScheme.Ticker.Name);
    }

    [Fact]
    public void Connector_can_bring_its_own_scheme()
    {
        var scheme = new IdentifierScheme("IB_CONID");

        Assert.Equal("IB_CONID", scheme.ToString());
        Assert.False(scheme.IsVenueScoped);
    }

    [Fact]
    public void Codes_of_a_provider_are_a_scheme_named_after_its_source()
    {
        var scheme = IdentifierScheme.ForSource(new Domain.MarketData.DataSource("MASSIVE"));

        Assert.Equal("MASSIVE", scheme.Name);
        Assert.False(scheme.IsVenueScoped);
    }

    [Theory]
    [InlineData("NJORD")]
    [InlineData("ISIN")]
    [InlineData("TICKER")]
    public void Source_cannot_take_the_name_of_a_standard_scheme(string name)
    {
        Assert.Throws<ArgumentException>(() => IdentifierScheme.ForSource(new Domain.MarketData.DataSource(name)));
    }

    [Fact]
    public void Only_tickers_are_venue_scoped()
    {
        Assert.True(IdentifierScheme.Ticker.IsVenueScoped);
        Assert.False(IdentifierScheme.Isin.IsVenueScoped);
    }

    [Theory]
    [InlineData("")]
    [InlineData("isin")]
    [InlineData("MY SCHEME")]
    [InlineData("A23456789012345678901234567890123")]
    public void Malformed_name_is_rejected(string name)
    {
        Assert.Throws<ArgumentException>(() => new IdentifierScheme(name));
    }
}
