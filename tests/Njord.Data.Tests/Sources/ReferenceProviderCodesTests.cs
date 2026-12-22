using Njord.Data.Sources;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Time;
using Njord.Reference;

namespace Njord.Data.Tests.Sources;

public sealed class ReferenceProviderCodesTests
{
    private static readonly DataSource _massive = new("MASSIVE");
    private static readonly DataSource _other = new("OTHER");
    private static readonly InstrumentId _meta = new(7);
    private static readonly DateOnly _renaming = new(2022, 6, 9);

    [Fact]
    public async Task Code_is_the_identifier_of_the_scheme_of_the_source_on_the_day()
    {
        using var reference = new InstrumentReference(new InMemoryReferenceDataStore([Meta()]));
        var codes = new ReferenceProviderCodes(reference);
        var cancellation = TestContext.Current.CancellationToken;

        Assert.Equal(new ProviderCode("FB", NjordSymbolClass.Equity), await codes.FindCodeAsync(_meta, _massive, _renaming.AddDays(-1), cancellation));
        Assert.Equal(new ProviderCode("META", NjordSymbolClass.Equity), await codes.FindCodeAsync(_meta, _massive, _renaming, cancellation));
        Assert.Null(await codes.FindCodeAsync(_meta, _other, _renaming, cancellation));
        Assert.Null(await codes.FindCodeAsync(new InstrumentId(8), _massive, _renaming, cancellation));
    }

    [Fact]
    public async Task Instrument_without_a_njord_symbol_on_the_day_has_no_class()
    {
        var code = new IdentifierMapping(_meta, new InstrumentIdentifier(IdentifierScheme.ForSource(_massive), "META"), ValidityPeriod.Since(DayRange.StartOf(_renaming)));
        var symbol = new IdentifierMapping(_meta, NjordSymbol.Parse("EQ:META.US").ToIdentifier(), ValidityPeriod.Since(DayRange.StartOf(_renaming.AddDays(1))));
        using var reference = new InstrumentReference(new InMemoryReferenceDataStore([new InstrumentEntry(_meta, "Meta Platforms", [symbol, code])]));
        var codes = new ReferenceProviderCodes(reference);

        var found = await codes.FindCodeAsync(_meta, _massive, _renaming, TestContext.Current.CancellationToken);

        Assert.Equal(new ProviderCode("META", NjordSymbolClass.None), found);
    }

    private static InstrumentEntry Meta()
    {
        var before = new ValidityPeriod(DayRange.StartOf(new DateOnly(2012, 5, 18)), DayRange.StartOf(_renaming));
        var after = ValidityPeriod.Since(DayRange.StartOf(_renaming));
        var scheme = IdentifierScheme.ForSource(_massive);
        return new InstrumentEntry(_meta, "Meta Platforms", [
            new IdentifierMapping(_meta, NjordSymbol.Parse("EQ:FB.US").ToIdentifier(), before),
            new IdentifierMapping(_meta, NjordSymbol.Parse("EQ:META.US").ToIdentifier(), after),
            new IdentifierMapping(_meta, new InstrumentIdentifier(scheme, "FB"), before),
            new IdentifierMapping(_meta, new InstrumentIdentifier(scheme, "META"), after)]);
    }
}
