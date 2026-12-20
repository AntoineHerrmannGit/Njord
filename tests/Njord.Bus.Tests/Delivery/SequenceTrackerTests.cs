using Njord.Bus.Delivery;
using Njord.Bus.Frames;
using Njord.Bus.Routing;
using Njord.Bus.Topics;
using Njord.Domain.Time;
using Njord.Serialization;

namespace Njord.Bus.Tests.Delivery;

public sealed class SequenceTrackerTests
{
    private static readonly Timestamp _now = Timestamp.FromDateTime(new DateTime(2026, 12, 18, 9, 0, 0, DateTimeKind.Utc));
    private static readonly Guid _feed = new("0190a5f0-0000-7000-8000-000000000001");
    private static readonly Guid _otherFeed = new("0190a5f0-0000-7000-8000-000000000002");
    private static readonly BusTopic _quote1842 = new("md.quote.1842");
    private static readonly ProducerTopic _source = new(_feed, _quote1842);

    private readonly OrderedQueue _queue = new(10_000, () => { });
    private readonly List<(ProducerTopic Source, long After)> _asked = [];

    #region Live flow

    [Fact]
    public void Events_in_sequence_are_handed_over_and_duplicates_dropped()
    {
        // Given
        var tracker = Tracker(CatchUpStrategy.Replay);

        // When the feed starts at 7, and 8 arrives twice
        Accept(tracker, _feed, 7, 8, 8, 9);

        // Then
        Assert.Equal(["feed 7", "feed 8", "feed 9"], Drain());
        Assert.Empty(_asked);
    }

    [Fact]
    public void Jump_holds_the_later_events_until_the_replayed_ones_fill_the_hole()
    {
        // Given a feed received up to 2, then 5 and 6
        var tracker = Tracker(CatchUpStrategy.Replay);
        Accept(tracker, _feed, 1, 2, 5, 6);

        // Then the router is asked once for what follows 2, and 5 and 6 wait
        Assert.Equal([(_source, 2L)], _asked);
        Assert.Equal(["feed 1", "feed 2"], Drain());

        // When 3 and 4 are replayed, and the replay answered
        Accept(tracker, _feed, 3, 4);
        tracker.CompleteReplay(_source, []);

        // Then everything is handed over in order
        Assert.Equal(["feed 3", "feed 4", "feed 5", "feed 6"], Drain());
    }

    [Fact]
    public void Events_the_router_no_longer_has_are_reported_at_their_place()
    {
        // Given a feed received up to 2, then 6
        var tracker = Tracker(CatchUpStrategy.Replay);
        Accept(tracker, _feed, 1, 2, 6);
        Drain();

        // When the router replays 5 only, and says 3 and 4 are gone
        Accept(tracker, _feed, 5);
        tracker.CompleteReplay(_source, [new BusGap(_quote1842, _feed, 3, 4)]);

        // Then the gap comes before 5 and 6
        Assert.Equal(["gap 3-4", "feed 5", "feed 6"], Drain());
    }

    [Fact]
    public void Hole_the_router_never_had_is_reported_rather_than_asked_again()
    {
        // Given a feed received up to 2, then 5
        var tracker = Tracker(CatchUpStrategy.Replay);
        Accept(tracker, _feed, 1, 2, 5);
        Drain();

        // When the router replays nothing and reports nothing
        tracker.CompleteReplay(_source, []);

        // Then
        Assert.Equal(["gap 3-4", "feed 5"], Drain());
        Assert.Single(_asked);
    }

    [Fact]
    public void Report_only_reports_the_jump_at_once_and_goes_on()
    {
        // Given
        var tracker = Tracker(CatchUpStrategy.ReportOnly);

        // When
        Accept(tracker, _feed, 1, 4, 5);

        // Then
        Assert.Equal(["feed 1", "gap 2-3", "feed 4", "feed 5"], Drain());
        Assert.Empty(_asked);
    }

    [Fact]
    public void Ignore_hands_over_everything_as_it_comes()
    {
        // Given
        var tracker = Tracker(CatchUpStrategy.Ignore);

        // When
        Accept(tracker, _feed, 1, 4, 4, 2);

        // Then
        Assert.Equal(["feed 1", "feed 4", "feed 4", "feed 2"], Drain());
    }

    #endregion

    #region After a reconnection

    [Fact]
    public void Catch_up_lists_where_the_subscription_stands_and_holds_what_arrives_meanwhile()
    {
        // Given a feed received up to 3, and the connection lost
        var tracker = Tracker(CatchUpStrategy.Replay);
        Accept(tracker, _feed, 1, 2, 3);
        Drain();
        tracker.OnConnectionLost();

        // When reconnected, the feed goes on live at 6, and another feed shows up at 10
        var request = tracker.BeginCatchUp(7, _now)!;
        Accept(tracker, _feed, 6);
        Accept(tracker, _otherFeed, 10);

        // Then the request gives the position on the known feed, nothing is asked source by source, nothing handed over
        Assert.Equal([new ReplayPosition(_source, 3)], request.Known);
        Assert.False(request.OnlyListed);
        Assert.Empty(_asked);
        Assert.Empty(Drain());

        // When the catch-up replays 4 and 5 of the feed, and 9 of the other one
        Accept(tracker, _feed, 4, 5);
        Accept(tracker, _otherFeed, 9);
        tracker.CompleteCatchUp([]);

        // Then the feed is handed over in order, and the other feed from 9
        Assert.Equal(["feed 4", "feed 5", "feed 6", "other 9", "other 10"], Drain());
    }

    [Fact]
    public void Catch_up_reports_the_gaps_of_each_source_before_the_events_that_follow()
    {
        // Given a feed received up to 3, the connection lost, then 9 received live once reconnected
        var tracker = Tracker(CatchUpStrategy.Replay);
        Accept(tracker, _feed, 1, 2, 3);
        Drain();
        tracker.OnConnectionLost();
        tracker.BeginCatchUp(7, _now);
        Accept(tracker, _feed, 9);

        // When the router replays 7 and 8, but evicted 4 to 6
        Accept(tracker, _feed, 7, 8);
        tracker.CompleteCatchUp([new BusGap(_quote1842, _feed, 4, 6)]);

        // Then
        Assert.Equal(["gap 4-6", "feed 7", "feed 8", "feed 9"], Drain());
    }

    [Fact]
    public void Catch_up_reports_only_that_anything_may_be_missing_after_a_router_restart()
    {
        // Given a feed received up to 3, the connection lost, then 9 received live once reconnected
        var tracker = Tracker(CatchUpStrategy.Replay);
        Accept(tracker, _feed, 1, 2, 3);
        Drain();
        tracker.OnConnectionLost();
        tracker.BeginCatchUp(7, _now);
        Accept(tracker, _feed, 9);

        // When the router restarted meanwhile: it reports that anything may be missing, and 4 to 8 for the feed
        tracker.CompleteCatchUp([BusGap.Anything, new BusGap(_quote1842, _feed, 4, 8)]);

        // Then anything may be missing is reported once, before what follows
        Assert.Equal(["gap anything", "feed 9"], Drain());
        Assert.Empty(_asked);
    }

    [Fact]
    public void Report_only_reports_that_anything_may_be_missing_after_a_reconnection()
    {
        // Given
        var tracker = Tracker(CatchUpStrategy.ReportOnly);
        Accept(tracker, _feed, 1);
        tracker.OnConnectionLost();

        // When
        var request = tracker.BeginCatchUp(7, _now);

        // Then
        Assert.Null(request);
        Assert.Equal(["feed 1", "gap anything"], Drain());
    }

    [Fact]
    public void Replay_lost_with_the_connection_is_covered_by_the_catch_up()
    {
        // Given a jump, whose replay fails as the connection is lost
        var tracker = Tracker(CatchUpStrategy.Replay);
        Accept(tracker, _feed, 1, 4);
        tracker.OnConnectionLost();
        tracker.AbandonReplay(_source);

        // When the catch-up of the reconnection replays 2 and 3
        tracker.BeginCatchUp(7, _now);
        Accept(tracker, _feed, 2, 3);
        tracker.CompleteCatchUp([]);

        // Then
        Assert.Equal(["feed 1", "feed 2", "feed 3", "feed 4"], Drain());
        Assert.Single(_asked);
    }

    #endregion

    private SequenceTracker Tracker(CatchUpStrategy strategy)
        => new(strategy, _queue, (source, after) => _asked.Add((source, after)));

    private static void Accept(SequenceTracker tracker, Guid producer, params long[] sequences)
    {
        foreach (var sequence in sequences)
        {
            var envelope = BusEnvelope.Event(new MessageTypeId(100), _quote1842, producer, sequence, _now);
            tracker.Accept(new BusFrame(envelope, ReadOnlyMemory<byte>.Empty));
        }
    }

    private List<string> Drain()
    {
        var items = new List<string>();
        while (_queue.TryDequeue(out var item))
        {
            items.Add(Describe(item));
        }

        return items;
    }

    private static string Describe(SubscriptionItem item)
    {
        if (item.Gap == null)
        {
            var envelope = item.Frame!.Envelope;
            return $"{(envelope.Producer == _feed ? "feed" : "other")} {envelope.Sequence}";
        }

        return item.Gap.IsOfOneSource ? $"gap {item.Gap.FirstMissing}-{item.Gap.LastMissing}" : "gap anything";
    }
}
