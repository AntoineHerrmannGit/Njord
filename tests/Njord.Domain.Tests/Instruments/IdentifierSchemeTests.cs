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
