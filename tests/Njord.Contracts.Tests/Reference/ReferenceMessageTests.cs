using Njord.Contracts.Reference;
using Njord.Domain.Instruments;
using Njord.Serialization;

namespace Njord.Contracts.Tests.Reference;

public sealed class ReferenceMessageTests
{
    private static readonly Guid _importId = Guid.Parse("5d1e8f5c-0f8e-4a9e-9f5b-1d2e3f4a5b6c");
    private static readonly InstrumentSummary _apple = new(new InstrumentId(1842), "EQ:AAPL.US", "Apple Inc.");

    [Fact]
    public void Requests_and_commands_round_trip_with_and_without_their_optional_parts()
    {
        AssertRoundTrips(new ResolveInstrument("EQ:FB.US", new DateOnly(2021, 6, 1)));
        AssertRoundTrips(new ResolveInstrument("EQ:META.US", null));
        AssertRoundTrips(new SearchInstruments("spx", null, 20));
        AssertRoundTrips(new ImportInstruments(_importId, "FUT:ES", "MASSIVE"));
        AssertRoundTrips(new ImportInstruments(_importId, "FUT:ES", null));
    }

    [Fact]
    public void Answers_round_trip()
    {
        AssertRoundTrips(new ResolvedInstrument(_apple, null));
        AssertRoundTrips(new ResolvedInstrument(null, "Unknown."));

        var found = RoundTrip(new InstrumentSearchResult([_apple], 12));
        Assert.Equal([_apple], found.Instruments);
        Assert.Equal(12, found.TotalCount);
    }

    [Fact]
    public void Finished_import_round_trips_with_its_refusals_and_warnings()
    {
        var refused = new RefusedInstrument("EQ:X.US", "Taken.");
        var finished = RoundTrip(new InstrumentImportFinished(
            _importId, "FUT:ES", InstrumentImportOutcome.SomeRefused, null, 3, 2, 1, 1, [refused], ["No history."]));

        Assert.Equal(_importId, finished.ImportId);
        Assert.Equal(InstrumentImportOutcome.SomeRefused, finished.Outcome);
        Assert.Equal((3, 2, 1, 1), (finished.ImportedCount, finished.CompletedCount, finished.AlreadyKnownCount, finished.RefusedCount));
        Assert.Equal([refused], finished.Refused);
        Assert.Equal(["No history."], finished.Warnings);
    }

    [Fact]
    public void Update_of_corporate_actions_round_trips_from_the_command_to_its_end()
    {
        AssertRoundTrips(new UpdateCorporateActions(_importId, "EQ:AAPL.US", null, null, false));
        AssertRoundTrips(new UpdateCorporateActions(_importId, "EQ:FB.US", new DateOnly(2021, 6, 1), "MASSIVE", true));

        var updated = RoundTrip(new CorporateActionsUpdated(
            _importId, new InstrumentId(1842), "EQ:AAPL.US", CorporateActionUpdateOutcome.Succeeded, null, 3, 2, 1, ["Left out."]));

        Assert.Equal((3, 2, 1), (updated.AddedCount, updated.CorrectedCount, updated.WithdrawnCount));
        Assert.Equal(CorporateActionUpdateOutcome.Succeeded, updated.Outcome);
        Assert.Equal(["Left out."], updated.Warnings);
        Assert.Equal("reference.actions.5d1e8f5c0f8e4a9e9f5b1d2e3f4a5b6c.updated", ReferenceTopics.CorporateActionsUpdated(_importId));
    }

    [Fact]
    public void End_of_an_import_is_on_a_topic_named_after_it()
        => Assert.Equal("reference.import.5d1e8f5c0f8e4a9e9f5b1d2e3f4a5b6c.finished", ReferenceTopics.ImportFinished(_importId));

    private static void AssertRoundTrips<TMessage>(TMessage message)
        where TMessage : IBusMessage<TMessage>
        => Assert.Equal(message, RoundTrip(message));

    private static TMessage RoundTrip<TMessage>(TMessage message)
        where TMessage : IBusMessage<TMessage>
    {
        var buffer = new byte[message.GetSerializedSize()];
        BusPayload.Write(buffer, message);
        return BusPayload.Read<TMessage>(buffer);
    }
}
