using Njord.Domain.Instruments;
using Njord.Domain.Time;

namespace Njord.Domain.Tests.Instruments;

public sealed class IdentifierMappingTests
{
    private static readonly InstrumentIdentifier _isin = new(IdentifierScheme.Isin, "US0378331005");
    private static readonly InstrumentId _apple = new(1842);

    [Fact]
    public void Mapping_applies_within_its_validity()
    {
        var mapping = new IdentifierMapping(_apple, _isin, new ValidityPeriod(new Timestamp(100), new Timestamp(200)));

        Assert.True(mapping.AppliesAt(new Timestamp(150)));
        Assert.False(mapping.AppliesAt(new Timestamp(200)));
    }

    [Fact]
    public void Ending_a_mapping_keeps_instrument_and_identifier()
    {
        var mapping = new IdentifierMapping(_apple, _isin, ValidityPeriod.Since(new Timestamp(100)));

        var ended = mapping.EndAt(new Timestamp(300));

        Assert.Equal(_apple, ended.Instrument);
        Assert.Equal(_isin, ended.Identifier);
        Assert.Equal(new Timestamp(300), ended.Validity.Until);
    }

    [Fact]
    public void Mapping_needs_an_assigned_instrument_and_an_identifier()
    {
        var always = ValidityPeriod.Since(Timestamp.MinValue);

        Assert.Throws<ArgumentException>(() => new IdentifierMapping(InstrumentId.None, _isin, always));
        Assert.Throws<ArgumentNullException>(() => new IdentifierMapping(_apple, null!, always));
    }

    [Fact]
    public void Text_shows_identifier_instrument_and_validity()
    {
        var mapping = new IdentifierMapping(_apple, _isin, ValidityPeriod.Since(Timestamp.UnixEpoch));

        Assert.Equal("ISIN:US0378331005 → #1842 [1970-01-01T00:00:00.000000000Z, open)", mapping.ToString());
    }
}
