using Njord.Data.Rates;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;

namespace Njord.Data.Tests.Rates;

public sealed class RateCurveIdTests
{
    [Fact]
    public void Written_identity_is_read_back()
    {
        var id = new RateCurveId(new Currency("EUR"), "ALL", new DataSource("ECB"));

        Assert.Equal("EUR.ALL.ECB", id.ToString());
        Assert.True(RateCurveId.TryParse("EUR.ALL.ECB", out var parsed));
        Assert.Equal(id, parsed);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("EUR.ECB")]
    [InlineData("EUR.ALL.ECB.X")]
    [InlineData("eur.ALL.ECB")]
    [InlineData("EUR.A/B.ECB")]
    [InlineData("EUR.ALL.")]
    public void Malformed_identity_is_refused(string? text)
        => Assert.False(RateCurveId.TryParse(text, out _));

    [Fact]
    public void Identity_needs_its_three_parts()
    {
        Assert.Throws<ArgumentException>(() => new RateCurveId(Currency.None, "ALL", new DataSource("ECB")));
        Assert.Throws<ArgumentException>(() => new RateCurveId(new Currency("EUR"), "all", new DataSource("ECB")));
        Assert.Throws<ArgumentException>(() => new RateCurveId(new Currency("EUR"), "ALL", default));
    }
}
