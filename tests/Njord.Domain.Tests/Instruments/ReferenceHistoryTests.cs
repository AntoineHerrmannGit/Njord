using Njord.Domain.Instruments;
using Njord.Domain.Instruments.Terms;
using Njord.Domain.Time;
using static Njord.Domain.Tests.Instruments.InstrumentSamples;

namespace Njord.Domain.Tests.Instruments;

public sealed class ReferenceHistoryTests
{
    [Fact]
    public void Instruments_at_a_point_in_time_leave_out_those_not_yet_known()
    {
        var reference = new ReferenceHistory([History(1, recordedAt: 100), History(2, recordedAt: 300)]);

        var known = reference.InstrumentsAt(new PointInTime(new Timestamp(2_000), new Timestamp(200)));

        Assert.Equal([new InstrumentId(1)], known.Select(instrument => instrument.Id));
        Assert.Equal(2, reference.InstrumentsAt(PointInTime.WithLatestKnowledge(new Timestamp(2_000))).Count);
    }

    [Fact]
    public void History_is_found_by_instrument()
    {
        var reference = new ReferenceHistory([History(1, recordedAt: 100)]);

        Assert.True(reference.TryGetHistory(new InstrumentId(1), out var history));
        Assert.Equal(new InstrumentId(1), history.Id);
        Assert.False(reference.TryGetHistory(new InstrumentId(2), out _));
    }

    [Fact]
    public void Instrument_has_one_history()
        => Assert.Throws<ArgumentException>(() => new ReferenceHistory([History(1, recordedAt: 100), History(1, recordedAt: 200)]));

    [Fact]
    public void Point_in_time_text_shows_both_instants()
    {
        Assert.Equal(
            $"valid at {new Timestamp(5)}, known at {new Timestamp(7)}", new PointInTime(new Timestamp(5), new Timestamp(7)).ToString());
        Assert.Equal($"valid at {new Timestamp(5)}, latest knowledge", PointInTime.WithLatestKnowledge(new Timestamp(5)).ToString());
    }

    private static InstrumentHistory History(int id, long recordedAt)
        => new(
        [
            new InstrumentVersion(
                new Instrument(
                    new InstrumentId(id), $"Share {id}", Nasdaq, Usd, QuoteConvention.Price, Listing, ShareRules, new EquityTerms(
                        EquityKind.CommonStock)),
                Listing,
                new Timestamp(recordedAt)),
        ]);
}
