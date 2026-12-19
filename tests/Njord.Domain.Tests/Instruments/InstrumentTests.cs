using Njord.Domain.Instruments;
using Njord.Domain.Time;

namespace Njord.Domain.Tests.Instruments;

public sealed class InstrumentTests
{
    private static readonly InstrumentId _id = new(1842);
    private static readonly Venue _nasdaq = new("XNAS");
    private static readonly Currency _usd = new("USD");
    private static readonly ValidityPeriod _listing = ValidityPeriod.Since(new Timestamp(1_000));

    [Fact]
    public void Instrument_exposes_its_definition()
    {
        var apple = Create();

        Assert.Equal(_id, apple.Id);
        Assert.Equal(AssetClass.Equity, apple.AssetClass);
        Assert.Equal(_nasdaq, apple.Venue);
        Assert.Equal(_usd, apple.Currency);
        Assert.Equal("#1842 Apple Inc. common stock (XNAS, USD)", apple.ToString());
    }

    [Fact]
    public void Instrument_is_listed_within_its_listing_period()
    {
        var apple = Create();

        Assert.False(apple.IsListedAt(new Timestamp(999)));
        Assert.True(apple.IsListedAt(new Timestamp(1_000)));
    }

    [Fact]
    public void Instruments_with_the_same_definition_are_equal()
    {
        Assert.Equal(Create(), Create());
        Assert.NotEqual(Create(), new Instrument(_id, "Apple Inc.", AssetClass.Equity, _nasdaq, _usd, _listing));
    }

    [Fact]
    public void Invalid_definition_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => new Instrument(InstrumentId.None, "Apple", AssetClass.Equity, _nasdaq, _usd, _listing));
        Assert.Throws<ArgumentException>(() => new Instrument(_id, " ", AssetClass.Equity, _nasdaq, _usd, _listing));
        Assert.Throws<ArgumentException>(() => new Instrument(_id, "Apple", AssetClass.None, _nasdaq, _usd, _listing));
        Assert.Throws<ArgumentException>(() => new Instrument(_id, "Apple", (AssetClass)99, _nasdaq, _usd, _listing));
        Assert.Throws<ArgumentException>(() => new Instrument(_id, "Apple", AssetClass.Equity, Venue.None, _usd, _listing));
        Assert.Throws<ArgumentException>(() => new Instrument(_id, "Apple", AssetClass.Equity, _nasdaq, Currency.None, _listing));
    }

    private static Instrument Create()
        => new(_id, "Apple Inc. common stock", AssetClass.Equity, _nasdaq, _usd, _listing);
}
