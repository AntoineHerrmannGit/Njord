using Njord.Contracts.Reference;
using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Reference;

namespace Njord.Host.Tests;

public sealed class InstrumentImportCommandTests
{
    private static readonly Guid _importId = Guid.NewGuid();
    private static readonly DataSource _massive = new("MASSIVE");
    private static readonly DataSource _other = new("OTHER");

    [Fact]
    public void Source_may_be_left_out_when_a_single_one_is_installed()
    {
        Assert.Null(InstrumentImportCommand.FindRejection(new ImportInstruments(_importId, "FUT:ES", null), [_massive], out var source));
        Assert.Equal(_massive, source);

        var rejection = InstrumentImportCommand.FindRejection(new ImportInstruments(_importId, "FUT:ES", null), [_massive, _other], out _);
        Assert.Contains("MASSIVE, OTHER", rejection, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("00000000-0000-0000-0000-000000000000", "FUT:ES", "MASSIVE", "identifier")]
    [InlineData("5d1e8f5c-0f8e-4a9e-9f5b-1d2e3f4a5b6c", "AAPL", "MASSIVE", "neither")]
    [InlineData("5d1e8f5c-0f8e-4a9e-9f5b-1d2e3f4a5b6c", "FUT:ES", "OTHER", "'OTHER'")]
    [InlineData("5d1e8f5c-0f8e-4a9e-9f5b-1d2e3f4a5b6c", "FUT:ES", "massive", "'massive'")]
    public void Command_that_cannot_be_carried_out_is_rejected_saying_why(string importId, string request, string source, string reason)
    {
        var command = new ImportInstruments(Guid.Parse(importId), request, source);

        Assert.Contains(reason, InstrumentImportCommand.FindRejection(command, [_massive], out _), StringComparison.Ordinal);
    }

    [Fact]
    public void Without_any_provider_the_import_is_rejected()
        => Assert.Contains("No provider", InstrumentImportCommand.FindRejection(new ImportInstruments(_importId, "FUT:ES", null), [], out _), StringComparison.Ordinal);

    [Fact]
    public void End_counts_each_outcome_and_tells_a_bounded_number_of_refusals()
    {
        var instruments = new List<ImportedInstrument>
        {
            new("FUT:ES.2027-03", new InstrumentId(1), ImportOutcome.Imported, null),
            new("FUT:ES.2027-06", new InstrumentId(2), ImportOutcome.Completed, null),
            new("FUT:ES.2027-09", new InstrumentId(3), ImportOutcome.AlreadyKnown, null),
        };
        var refusedCount = InstrumentImportFinished.LargestRefusedCount + 1;
        instruments.AddRange(Enumerable.Repeat(new ImportedInstrument("X", InstrumentId.None, ImportOutcome.Refused, "Taken."), refusedCount));

        var finished = InstrumentImportCommand.Finish(new ImportInstruments(_importId, "FUT:ES", null), ImportReport.Done(instruments, ["A warning."]));

        Assert.Equal(InstrumentImportOutcome.SomeRefused, finished.Outcome);
        Assert.Equal((1, 1, 1, refusedCount), (finished.ImportedCount, finished.CompletedCount, finished.AlreadyKnownCount, finished.RefusedCount));
        Assert.Equal(InstrumentImportFinished.LargestRefusedCount, finished.Refused.Count);
        Assert.Equal(["A warning."], finished.Warnings);
    }

    [Fact]
    public void Failure_of_the_provider_is_told_with_its_reason()
    {
        var finished = InstrumentImportCommand.Finish(new ImportInstruments(_importId, "FUT:ES", null), ImportReport.Failed("No API key."));

        Assert.Equal((InstrumentImportOutcome.ProviderFailed, "No API key."), (finished.Outcome, finished.Reason));
    }
}
