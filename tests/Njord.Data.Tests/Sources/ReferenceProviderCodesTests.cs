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

        Assert.Equal("FB", await codes.FindCodeAsync(_meta, _massive, _renaming.AddDays(-1), cancellation));
        Assert.Equal("META", await codes.FindCodeAsync(_meta, _massive, _renaming, cancellation));
        Assert.Null(await codes.FindCodeAsync(_meta, _other, _renaming, cancellation));
        Assert.Null(await codes.FindCodeAsync(new InstrumentId(8), _massive, _renaming, cancellation));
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
