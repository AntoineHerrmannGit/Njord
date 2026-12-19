using Njord.Domain.Instruments;
using Njord.Domain.Instruments.Terms;
using Njord.Domain.Time;
using static Njord.Domain.Tests.Instruments.InstrumentSamples;

namespace Njord.Domain.Tests.Instruments;

public sealed class InstrumentHistoryTests
{
    [Fact]
    public void Version_valid_at_the_instant_is_returned()
    {
        var history = new InstrumentHistory(
        [
            Version("Old name", Period(1_000, 5_000), recordedAt: 100),
            Version("New name", Period(5_000), recordedAt: 100),
        ]);

        Assert.Equal("Old name", NameAt(history, validAt: 4_999, knownAt: 200));
        Assert.Equal("New name", NameAt(history, validAt: 5_000, knownAt: 200));
        Assert.Null(NameAt(history, validAt: 999, knownAt: 200));
    }

    [Fact]
    public void Correction_applies_only_from_its_recording()
    {
        var history = new InstrumentHistory(
        [
            Version("Wrong name", Period(1_000), recordedAt: 100),
            Version("Corrected name", Period(1_000), recordedAt: 300),
        ]);

        Assert.Equal("Wrong name", NameAt(history, validAt: 2_000, knownAt: 299));
        Assert.Equal("Corrected name", NameAt(history, validAt: 2_000, knownAt: 300));
        Assert.Equal("Corrected name", history.TryGetAt(PointInTime.WithLatestKnowledge(new Timestamp(2_000)), out var latest)
            ? latest.Name
            : null);
    }

    [Fact]
    public void Nothing_is_known_before_the_first_recording()
    {
        var history = new InstrumentHistory([Version("Name", Period(1_000), recordedAt: 100)]);

        Assert.Null(NameAt(history, validAt: 2_000, knownAt: 99));
    }

    [Fact]
    public void Partial_correction_overrides_only_its_period()
    {
        var history = new InstrumentHistory(
        [
            Version("Original", Period(1_000), recordedAt: 100),
            Version("Corrected", Period(2_000, 3_000), recordedAt: 200),
        ]);

        Assert.Equal("Original", NameAt(history, validAt: 1_500, knownAt: 250));
        Assert.Equal("Corrected", NameAt(history, validAt: 2_500, knownAt: 250));
        Assert.Equal("Original", NameAt(history, validAt: 3_500, knownAt: 250));
    }

    [Fact]
    public void Known_versions_must_leave_no_gap()
    {
        Assert.Throws<ArgumentException>(() => new InstrumentHistory(
        [
            Version("First", Period(1_000, 2_000), recordedAt: 100),
            Version("Second", Period(3_000), recordedAt: 100),
        ]));

        // The gap exists while only the first two versions are known, even though a later one fills it.
        Assert.Throws<ArgumentException>(() => new InstrumentHistory(
        [
            Version("First", Period(1_000, 2_000), recordedAt: 100),
            Version("Second", Period(3_000), recordedAt: 100),
            Version("Filler", Period(2_000, 3_000), recordedAt: 200),
        ]));
    }

    [Fact]
    public void Versions_recorded_together_must_not_overlap()
        => Assert.Throws<ArgumentException>(() => new InstrumentHistory(
        [
            Version("First", Period(1_000, 3_000), recordedAt: 100),
            Version("Second", Period(2_000), recordedAt: 100),
        ]));

    [Fact]
    public void History_describes_one_instrument_and_has_a_version()
    {
        var other = new Instrument(
            new InstrumentId(99), "Other", Nasdaq, Usd, QuoteConvention.Price, Listing, ShareRules,
            new EquityTerms(EquityKind.CommonStock));

        Assert.Throws<ArgumentException>(() => new InstrumentHistory([]));
        Assert.Throws<ArgumentException>(() => new InstrumentHistory(
        [
            Version("Name", Period(1_000), recordedAt: 100),
            new InstrumentVersion(other, Period(1_000), new Timestamp(100)),
        ]));
    }

    [Fact]
    public void Recording_appends_a_version_after_the_latest_one()
    {
        var history = new InstrumentHistory([Version("Old name", Period(1_000), recordedAt: 100)]);

        var renamed = history
            .Record(Version("Old name", Period(1_000, 5_000), recordedAt: 200))
            .Record(Version("New name", Period(5_000), recordedAt: 200));

        Assert.Equal(3, renamed.Versions.Count);
        Assert.Equal(new Timestamp(200), renamed.LastRecordedAt);
        Assert.Equal("New name", NameAt(renamed, validAt: 6_000, knownAt: 200));
        Assert.Equal("Old name", NameAt(renamed, validAt: 6_000, knownAt: 199));
        Assert.Throws<ArgumentException>(() => renamed.Record(Version("Late", Period(1_000), recordedAt: 150)));
    }

    [Fact]
    public void Versions_are_kept_in_order_of_recording()
    {
        var history = new InstrumentHistory(
        [
            Version("Corrected", Period(1_000), recordedAt: 300),
            Version("Original", Period(1_000), recordedAt: 100),
        ]);

        Assert.Equal(["Original", "Corrected"], history.Versions.Select(version => version.Instrument.Name));
        Assert.Equal(Id, history.Id);
    }

    private static InstrumentVersion Version(string name, ValidityPeriod validity, long recordedAt)
        => new(
            new Instrument(Id, name, Nasdaq, Usd, QuoteConvention.Price, Listing, ShareRules, new EquityTerms(EquityKind.CommonStock)),
            validity,
            new Timestamp(recordedAt));

    private static ValidityPeriod Period(long from, long? until = null)
        => until is null ? ValidityPeriod.Since(new Timestamp(from)) : new ValidityPeriod(new Timestamp(from), new Timestamp(until.Value));

    private static string? NameAt(InstrumentHistory history, long validAt, long knownAt)
        => history.TryGetAt(new PointInTime(new Timestamp(validAt), new Timestamp(knownAt)), out var instrument) ? instrument.Name : null;
}
