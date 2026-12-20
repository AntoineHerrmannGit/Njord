using Njord.Bus.Delivery;
using Njord.Bus.Frames;
using Njord.Bus.Topics;
using Njord.Domain.Time;
using Njord.Serialization;

namespace Njord.Bus.Tests.Delivery;

public sealed class OrderedQueueTests
{
    private static readonly Timestamp _start = Timestamp.FromDateTime(new DateTime(2026, 12, 18, 9, 0, 0, DateTimeKind.Utc));
    private static readonly MessageTypeId _quote = new(100);
    private static readonly Guid _feed = new("0190a5f0-0000-7000-8000-000000000001");
    private static readonly BusTopic _quote1842 = new("md.quote.1842");
    private static readonly BusTopic _quote7 = new("md.quote.7");

    private int _fallsBehind;

    [Fact]
    public void Events_beyond_the_bound_are_reported_as_one_gap_per_source_once_half_is_caught_up()
    {
        // Given a queue of four events, full, then two more quotes of 1842 and one of 7
        var queue = new OrderedQueue(4, () => _fallsBehind++);
        foreach (var sequence in new long[] { 1, 2, 3, 4 })
        {
            Assert.True(queue.Enqueue(Event(_quote1842, sequence)));
        }

        Assert.False(queue.Enqueue(Event(_quote1842, 5)));
        Assert.False(queue.Enqueue(Event(_quote1842, 6)));
        Assert.False(queue.Enqueue(Event(_quote7, 1)));

        // When the handler takes two events, then a new quote arrives
        Take(queue);
        Take(queue);
        Assert.True(queue.Enqueue(Event(_quote1842, 7)));

        // Then the quotes refused come as gaps where they were, before the new one
        Assert.Equal(1, _fallsBehind);
        Assert.Equal(["md.quote.1842 3", "md.quote.1842 4", "gap md.quote.1842 5-6", "gap md.quote.7 1-1", "md.quote.1842 7"], Drain(queue));
    }

    [Fact]
    public void Command_is_refused_while_the_queue_is_full_and_leaves_no_gap()
    {
        // Given a queue of two commands, full
        var queue = new OrderedQueue(2, () => _fallsBehind++);
        Assert.True(queue.Enqueue(Command()));
        Assert.True(queue.Enqueue(Command()));

        // When a third arrives, then the handler takes one, then a fourth arrives
        var isThirdAccepted = queue.Enqueue(Command());
        Take(queue);
        var isFourthAccepted = queue.Enqueue(Command());

        // Then
        Assert.False(isThirdAccepted);
        Assert.True(isFourthAccepted);
        Assert.Equal(["command", "command"], Drain(queue));
    }

    [Fact]
    public void Gap_found_by_the_catch_up_is_queued_even_when_full()
    {
        // Given a full queue
        var queue = new OrderedQueue(1, () => _fallsBehind++);
        Assert.True(queue.Enqueue(Event(_quote1842, 1)));

        // When
        queue.EnqueueGap(new BusGap(_quote7, _feed, 3, 4));

        // Then
        Assert.Equal(["md.quote.1842 1", "gap md.quote.7 3-4"], Drain(queue));
    }

    [Fact]
    public void Each_time_the_queue_falls_behind_is_told()
    {
        // Given a queue of two events that falls behind, then catches up
        var queue = new OrderedQueue(2, () => _fallsBehind++);
        queue.Enqueue(Event(_quote1842, 1));
        queue.Enqueue(Event(_quote1842, 2));
        queue.Enqueue(Event(_quote1842, 3));
        Drain(queue);

        // When it falls behind again
        queue.Enqueue(Event(_quote1842, 4));
        queue.Enqueue(Event(_quote1842, 5));
        queue.Enqueue(Event(_quote1842, 6));

        // Then
        Assert.Equal(2, _fallsBehind);
    }

    private static BusFrame Event(BusTopic topic, long sequence)
        => new(BusEnvelope.Event(_quote, topic, _feed, sequence, _start), ReadOnlyMemory<byte>.Empty);

    private static BusFrame Command()
        => new(BusEnvelope.Command(_quote, new BusTopic("exec.quote.place"), Guid.CreateVersion7(), new BusTopic("_inbox.strategy"), _start), ReadOnlyMemory<byte>.Empty);

    private static void Take(OrderedQueue queue)
        => Assert.True(queue.TryDequeue(out _));

    private static List<string> Drain(OrderedQueue queue)
    {
        var items = new List<string>();
        while (queue.TryDequeue(out var item))
        {
            items.Add(Describe(item));
        }

        return items;
    }

    private static string Describe(SubscriptionItem item)
    {
        if (item.Gap != null)
        {
            return $"gap {item.Gap.Topic} {item.Gap.FirstMissing}-{item.Gap.LastMissing}";
        }

        var envelope = item.Frame!.Envelope;
        if (envelope.Kind == MessageKind.Command)
        {
            return "command";
        }

        return $"{envelope.Topic} {envelope.Sequence}";
    }
}
