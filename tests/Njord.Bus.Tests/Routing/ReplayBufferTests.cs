using Njord.Bus.Frames;
using Njord.Bus.Routing;
using Njord.Bus.Topics;
using Njord.Domain.Time;
using Njord.Serialization;

namespace Njord.Bus.Tests.Routing;

public sealed class ReplayBufferTests
{
    private static readonly Timestamp _start = Timestamp.FromDateTime(new DateTime(2026, 12, 18, 9, 0, 0, DateTimeKind.Utc));
    private static readonly MessageTypeId _quote = new(100);
    private static readonly MessageTypeId _volume = new(101);
    private static readonly Guid _feed = new("0190a5f0-0000-7000-8000-000000000001");
    private static readonly Guid _otherFeed = new("0190a5f0-0000-7000-8000-000000000002");
    private static readonly BusTopic _quote1842 = new("md.quote.1842");
    private static readonly SubscriptionRoute _quotes = new(7, new TopicPattern("md.quote.*"), MessageKind.Event, _quote);

    #region What is replayed

    [Fact]
    public void Events_after_the_position_of_the_client_are_replayed_in_the_order_recorded()
    {
        // Given five quotes of a feed on 1842 and two of another feed, interleaved
        var buffer = new ReplayBuffer(BusReplayLimits.Default, _start);
        Record(buffer, _feed, _quote1842, 1, 2, 3);
        Record(buffer, _otherFeed, _quote1842, 1);
        Record(buffer, _feed, _quote1842, 4, 5);
        Record(buffer, _otherFeed, _quote1842, 2);

        // When the client received up to 3 from the first feed, and nothing from the other
        var outcome = buffer.Collect(_quotes, Request(onlyListed: false, (_feed, _quote1842, 3)), _start);

        // Then
        Assert.Equal(["other 1", "feed 4", "feed 5", "other 2"], outcome.Frames.Select(Describe));
        Assert.Empty(outcome.Gaps);
    }

    [Fact]
    public void Sources_unknown_to_the_client_are_left_out_when_it_asks_only_for_its_own()
    {
        // Given quotes of two feeds
        var buffer = new ReplayBuffer(BusReplayLimits.Default, _start);
        Record(buffer, _feed, _quote1842, 1, 2);
        Record(buffer, _otherFeed, _quote1842, 1);

        // When
        var outcome = buffer.Collect(_quotes, Request(onlyListed: true, (_feed, _quote1842, 1)), _start);

        // Then
        Assert.Equal(["feed 2"], outcome.Frames.Select(Describe));
    }

    [Fact]
    public void Only_what_the_subscription_matches_and_was_recorded_since_it_began_is_replayed()
    {
        // Given a quote recorded before the subscription began, then a quote and a volume on 1842, and a quote of
        // another market
        var buffer = new ReplayBuffer(BusReplayLimits.Default, _start);
        Record(buffer, _feed, _quote1842, 1);
        var since = _start + TimeSpanNs.FromSeconds(1);
        buffer.Record(Event(_feed, _quote1842, 2, _quote), since);
        buffer.Record(Event(_feed, new BusTopic("md.volume.1842"), 1, _volume), since);
        buffer.Record(Event(_feed, new BusTopic("fx.quote.eurusd"), 1, _quote), since);

        // When
        var outcome = buffer.Collect(_quotes, new ReplayRequest(_quotes.Id, since, OnlyListed: false, []), since);

        // Then
        Assert.Equal(["feed 2"], outcome.Frames.Select(Describe));
    }

    [Fact]
    public void Commands_requests_and_replies_are_never_kept()
    {
        // Given a command recorded
        var buffer = new ReplayBuffer(BusReplayLimits.Default, _start);
        var command = BusEnvelope.Command(_quote, _quote1842, Guid.NewGuid(), new BusTopic("_inbox.client"), _start);
        buffer.Record(new BusFrame(command, ReadOnlyMemory<byte>.Empty), _start);

        // When
        var commands = new SubscriptionRoute(8, new TopicPattern("md.quote.*"), MessageKind.Command, _quote);
        var outcome = buffer.Collect(commands, Request(onlyListed: false), _start);

        // Then
        Assert.Empty(outcome.Frames);
    }

    #endregion

    #region What is gone for good

    [Fact]
    public void Events_evicted_by_the_bound_of_their_topic_are_reported_missing()
    {
        // Given a topic bounded to 3 events, and 10 quotes
        var buffer = new ReplayBuffer(new BusReplayLimits { MaximumEventsPerTopic = 3 }, _start);
        Record(buffer, _feed, _quote1842, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10);

        // When the client received up to 4
        var outcome = buffer.Collect(_quotes, Request(onlyListed: false, (_feed, _quote1842, 4)), _start);

        // Then 5 to 7 are gone, 8 to 10 are replayed
        Assert.Equal(new BusGap(_quote1842, _feed, 5, 7), Assert.Single(outcome.Gaps));
        Assert.Equal(["feed 8", "feed 9", "feed 10"], outcome.Frames.Select(Describe));
    }

    [Fact]
    public void Oldest_events_of_any_topic_leave_first_once_the_buffer_holds_too_many_bytes()
    {
        // Given a buffer of about two events, and quotes on two topics
        var size = BusFrameCodec.GetSize(Event(_feed, _quote1842, 1, _quote));
        var buffer = new ReplayBuffer(new BusReplayLimits { MaximumBytes = size * 2 }, _start);
        Record(buffer, _feed, _quote1842, 1);
        Record(buffer, _feed, new BusTopic("md.quote.2001"), 1);
        Record(buffer, _feed, _quote1842, 2);

        // When
        var outcome = buffer.Collect(_quotes, Request(onlyListed: false), _start);

        // Then the first quote of 1842 is gone
        Assert.Equal(["feed 1", "feed 2"], outcome.Frames.Select(Describe));
        Assert.Equal(new BusGap(_quote1842, _feed, 1, 1), Assert.Single(outcome.Gaps));
    }

    [Fact]
    public void Oldest_event_of_the_buffer_leaves_first_after_a_topic_evicted_its_own()
    {
        // Given room for three events, two per topic, and the first quote of 1842 pushed out by its topic
        var size = BusFrameCodec.GetSize(Event(_feed, _quote1842, 1, _quote));
        var buffer = new ReplayBuffer(new BusReplayLimits { MaximumBytes = size * 3, MaximumEventsPerTopic = 2 }, _start);
        var quote2001 = new BusTopic("md.quote.2001");
        Record(buffer, _feed, _quote1842, 1);
        Record(buffer, _feed, quote2001, 1);
        Record(buffer, _feed, _quote1842, 2, 3);

        // When a fourth event needs room
        Record(buffer, _feed, quote2001, 2);

        // Then the oldest left is the first quote of 2001, recorded before the second of 1842
        var outcome = buffer.Collect(_quotes, Request(onlyListed: false), _start);
        Assert.Equal(["md.quote.1842 2", "md.quote.1842 3", "md.quote.2001 2"], outcome.Frames.Select(DescribeWithTopic));
    }

    [Fact]
    public void Topic_emptied_then_published_again_is_kept_anew()
    {
        // Given room for one event: the quote of 1842 pushed out by one of 2001
        var size = BusFrameCodec.GetSize(Event(_feed, _quote1842, 1, _quote));
        var buffer = new ReplayBuffer(new BusReplayLimits { MaximumBytes = size }, _start);
        Record(buffer, _feed, _quote1842, 1);
        Record(buffer, _feed, new BusTopic("md.quote.2001"), 1);

        // When 1842 is quoted again
        Record(buffer, _feed, _quote1842, 2);

        // Then
        var outcome = buffer.Collect(_quotes, Request(onlyListed: false), _start);
        Assert.Equal(["md.quote.1842 2"], outcome.Frames.Select(DescribeWithTopic));
    }

    [Fact]
    public void Events_older_than_the_maximum_age_are_evicted()
    {
        // Given a quote recorded six minutes ago, with a maximum age of five
        var buffer = new ReplayBuffer(new BusReplayLimits { MaximumAge = TimeSpan.FromMinutes(5) }, _start);
        Record(buffer, _feed, _quote1842, 1);

        // When
        var outcome = buffer.Collect(_quotes, Request(onlyListed: false), _start + TimeSpanNs.FromSeconds(360));

        // Then
        Assert.Empty(outcome.Frames);
        Assert.Equal(new BusGap(_quote1842, _feed, 1, 1), Assert.Single(outcome.Gaps));
    }

    [Fact]
    public void Router_started_after_the_subscription_reports_that_anything_may_be_missing()
    {
        // Given a router started at 9:01, the feed going on at 42 after the restart
        var startedAt = _start + TimeSpanNs.FromSeconds(60);
        var buffer = new ReplayBuffer(BusReplayLimits.Default, startedAt);
        buffer.Record(Event(_feed, _quote1842, 42, _quote), startedAt);

        // When a subscription begun at 9:00, which received up to 30 from the feed and up to 5 from another, catches up
        var outcome = buffer.Collect(_quotes, Request(onlyListed: false, (_feed, _quote1842, 30), (_otherFeed, _quote1842, 5)), startedAt);

        // Then
        Assert.Equal(["feed 42"], outcome.Frames.Select(Describe));
        Assert.Contains(BusGap.Anything, outcome.Gaps);
        Assert.Contains(new BusGap(_quote1842, _feed, 31, 41), outcome.Gaps);
        Assert.Contains(new BusGap(_quote1842, _otherFeed, 6, 0), outcome.Gaps);
    }

    [Fact]
    public void Nothing_is_missing_when_the_router_kept_everything_since_the_subscription_began()
    {
        // Given quotes of a feed that started at 12 before the subscription began, all kept
        var buffer = new ReplayBuffer(BusReplayLimits.Default, _start);
        Record(buffer, _feed, _quote1842, 12, 13, 14);

        // When the subscription received nothing yet
        var outcome = buffer.Collect(_quotes, Request(onlyListed: false), _start);

        // Then
        Assert.Equal(3, outcome.Frames.Count);
        Assert.Empty(outcome.Gaps);
    }

    #endregion

    private static void Record(ReplayBuffer buffer, Guid producer, BusTopic topic, params long[] sequences)
    {
        foreach (var sequence in sequences)
        {
            buffer.Record(Event(producer, topic, sequence, _quote), _start);
        }
    }

    private static ReplayRequest Request(bool onlyListed, params (Guid Producer, BusTopic Topic, long Last)[] known)
        => new(_quotes.Id, _start, onlyListed, known.Select(position => new ReplayPosition(new ProducerTopic(position.Producer, position.Topic), position.Last)).ToList());

    private static BusFrame Event(Guid producer, BusTopic topic, long sequence, MessageTypeId type)
        => new(BusEnvelope.Event(type, topic, producer, sequence, _start), new byte[16]);

    private static string DescribeWithTopic(BusFrame frame)
        => $"{frame.Envelope.Topic} {frame.Envelope.Sequence}";

    private static string Describe(BusFrame frame)
        => $"{(frame.Envelope.Producer == _feed ? "feed" : "other")} {frame.Envelope.Sequence}";
}
