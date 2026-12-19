using Njord.Domain.Instruments;

namespace Njord.Domain.Tests.Instruments;

public sealed class InstrumentIdentifierTests
{
    private static readonly Venue _nasdaq = new("XNAS");

    [Theory]
    [InlineData("US0378331005")]
    [InlineData("FR0000120271")]
    [InlineData("DE0007164600")]
    [InlineData("GB0002634946")]
    public void Valid_isin_is_accepted(string isin)
    {
        var identifier = new InstrumentIdentifier(IdentifierScheme.Isin, isin);

        Assert.Equal($"ISIN:{isin}", identifier.ToString());
    }

    [Theory]
    [InlineData("US0378331006")]
    [InlineData("US037833100")]
    [InlineData("1S0378331005")]
    [InlineData("us0378331005")]
    [InlineData("US03783310#5")]
    public void Isin_with_bad_format_or_check_digit_is_rejected(string isin)
    {
        Assert.Throws<ArgumentException>(() => new InstrumentIdentifier(IdentifierScheme.Isin, isin));
    }

    [Theory]
    [InlineData("BBG000B9XRY4")]
    [InlineData("BBG000BLNNH6")]
    [InlineData("BBG000BPH459")]
    public void Valid_figi_is_accepted(string figi)
    {
        Assert.True(InstrumentIdentifier.TryCreate(IdentifierScheme.Figi, figi, null, out _));
    }

    [Theory]
    [InlineData("BBG000B9XRY5")]
    [InlineData("BBA000B9XRY4")]
    [InlineData("BBG000BAXRY4")]
    [InlineData("BBG000B9XRY")]
    public void Figi_with_bad_format_or_check_digit_is_rejected(string figi)
    {
        Assert.False(InstrumentIdentifier.TryCreate(IdentifierScheme.Figi, figi, null, out var identifier));
        Assert.Null(identifier);
    }

    [Fact]
    public void Ticker_needs_a_venue()
    {
        Assert.Throws<ArgumentException>(() => new InstrumentIdentifier(IdentifierScheme.Ticker, "AAPL"));
        Assert.Equal("TICKER:AAPL@XNAS", new InstrumentIdentifier(IdentifierScheme.Ticker, "AAPL", _nasdaq).ToString());
    }

    [Fact]
    public void Undefined_venue_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => new InstrumentIdentifier(IdentifierScheme.Ticker, "AAPL", Venue.None));
    }

    [Theory]
    [InlineData("")]
    [InlineData("AA PL")]
    [InlineData(" AAPL")]
    public void Blank_or_spaced_value_is_rejected(string value)
    {
        Assert.Throws<ArgumentException>(() => new InstrumentIdentifier(new IdentifierScheme("VENDOR"), value));
    }

    [Fact]
    public void Undefined_scheme_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => new InstrumentIdentifier(default, "AAPL"));
    }

    [Fact]
    public void Identifiers_are_equal_by_scheme_value_and_venue()
    {
        var ticker = new InstrumentIdentifier(IdentifierScheme.Ticker, "AAPL", _nasdaq);

        Assert.Equal(ticker, new InstrumentIdentifier(IdentifierScheme.Ticker, "AAPL", new Venue("XNAS")));
        Assert.NotEqual(ticker, new InstrumentIdentifier(IdentifierScheme.Ticker, "AAPL", new Venue("BATS")));
    }
}
