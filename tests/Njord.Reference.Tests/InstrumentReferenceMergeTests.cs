using Njord.Domain.Instruments;
using static Njord.Reference.Tests.ReferenceSamples;

namespace Njord.Reference.Tests;

public sealed class InstrumentReferenceMergeTests
{
    private static readonly DateOnly _today = new(2026, 12, 22);

    private static CancellationToken Cancellation
        => TestContext.Current.CancellationToken;

    [Fact]
    public async Task New_instruments_are_registered_in_order_and_saved_once()
    {
        var store = new CountingReferenceDataStore([Meta(7)]);
        using var reference = new InstrumentReference(store);

        var outcomes = await reference.MergeAsync([
            Description("ES March 2027", "FUT:ES.2027-03", AtMassive("ESH7")),
            Description("ES June 2027", "FUT:ES.2027-06", AtMassive("ESM7"))], Cancellation);

        Assert.Equal([ImportOutcome.Imported, ImportOutcome.Imported], outcomes.Select(outcome => outcome.Outcome));
        Assert.Equal([new InstrumentId(8), new InstrumentId(9)], outcomes.Select(outcome => outcome.Instrument));
        Assert.Equal("FUT:ES.2027-06", outcomes[1].Symbol);
        Assert.Equal(1, store.Saves);
        Assert.Equal(new InstrumentId(9), await reference.ResolveAsync(NjordSymbol.Parse("FUT:ES.2027-06"), _today, Cancellation));
    }

    [Fact]
    public async Task Instrument_entered_by_hand_is_completed_with_the_schemes_it_lacks()
    {
        using var reference = new InstrumentReference(new InMemoryReferenceDataStore([Entry(1, "S&P 500 (by hand)", "IDX:SPX")]));

        var outcomes = await reference.MergeAsync([Description("S&P 500 Index", "IDX:SPX", AtMassive("I:SPX"))], Cancellation);

        Assert.Equal(ImportOutcome.Completed, outcomes[0].Outcome);
        Assert.Equal(new InstrumentId(1), outcomes[0].Instrument);
        var entry = await reference.FindEntryAsync(new InstrumentId(1), Cancellation);
        Assert.Equal("S&P 500 (by hand)", entry!.Name);
        Assert.Equal("I:SPX", entry.ValueOn(Massive, _today));
    }

    [Fact]
    public async Task Instrument_known_with_all_its_identifiers_is_left_as_it_is()
    {
        var store = new CountingReferenceDataStore([Entry(1, "S&P 500", "IDX:SPX", AtMassive("I:SPX"))]);
        using var reference = new InstrumentReference(store);

        var outcomes = await reference.MergeAsync([Description("S&P 500 Index", "IDX:SPX", AtMassive("I:SPX"))], Cancellation);

        Assert.Equal(ImportOutcome.AlreadyKnown, outcomes[0].Outcome);
        Assert.Equal(0, store.Saves);
    }

    [Fact]
    public async Task Description_whose_identifiers_designate_two_instruments_is_refused()
    {
        using var reference = new InstrumentReference(new InMemoryReferenceDataStore([
            Entry(1, "S&P 500", "IDX:SPX"),
            Entry(2, "Something else", "IDX:OTHER", AtMassive("I:SPX"))]));

        var outcomes = await reference.MergeAsync([Description("S&P 500 Index", "IDX:SPX", AtMassive("I:SPX"))], Cancellation);

        Assert.Equal(ImportOutcome.Refused, outcomes[0].Outcome);
        Assert.Equal(InstrumentId.None, outcomes[0].Instrument);
        Assert.Contains("#1, #2", outcomes[0].Reason, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Invalid_description_is_refused_and_the_others_are_kept()
    {
        using var reference = new InstrumentReference(new InMemoryReferenceDataStore());
        var withoutSymbol = new InstrumentDescription("No symbol", [DatedIdentifier.Always(AtMassive("X"))]);

        var outcomes = await reference.MergeAsync([withoutSymbol, Description("Apple Inc.", "EQ:AAPL.US", AtMassive("AAPL"))], Cancellation);

        Assert.Equal(ImportOutcome.Refused, outcomes[0].Outcome);
        Assert.Equal("No symbol", outcomes[0].Symbol);
        Assert.Contains("no Njord symbol", outcomes[0].Reason, StringComparison.Ordinal);
        Assert.Equal(ImportOutcome.Imported, outcomes[1].Outcome);
        Assert.Equal(new InstrumentId(1), outcomes[1].Instrument);
    }

    [Fact]
    public async Task Same_contract_twice_in_a_family_is_imported_once()
    {
        using var reference = new InstrumentReference(new InMemoryReferenceDataStore());
        var contract = Description("ES March 2027", "FUT:ES.2027-03", AtMassive("ESH7"));

        var outcomes = await reference.MergeAsync([contract, contract], Cancellation);

        Assert.Equal([ImportOutcome.Imported, ImportOutcome.AlreadyKnown], outcomes.Select(outcome => outcome.Outcome));
    }

    [Fact]
    public async Task Ticker_history_becomes_dated_symbols_of_one_instrument()
    {
        using var reference = new InstrumentReference(new InMemoryReferenceDataStore());
        var meta = new InstrumentDescription("Meta Platforms", [
            new DatedIdentifier(NjordSymbol.Parse("EQ:FB.US").ToIdentifier(), Listing, Renaming),
            DatedIdentifier.Since(NjordSymbol.Parse("EQ:META.US").ToIdentifier(), Renaming)]);

        var outcomes = await reference.MergeAsync([meta], Cancellation);

        Assert.Equal("EQ:META.US", outcomes[0].Symbol);
        Assert.Equal(outcomes[0].Instrument, await reference.ResolveAsync(NjordSymbol.Parse("EQ:FB.US"), Renaming.AddDays(-1), Cancellation));
        Assert.Equal(outcomes[0].Instrument, await reference.ResolveAsync(NjordSymbol.Parse("EQ:META.US"), _today, Cancellation));
    }
}
