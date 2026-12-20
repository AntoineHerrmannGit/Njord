using Njord.Bus.Frames;
using Njord.Bus.Routing;
using Njord.Bus.Topics;
using Njord.Domain.Time;
using Njord.Serialization;

namespace Njord.Bus.Tests.Routing;

public sealed class ReplayTopicTests
{
    private static readonly Timestamp _start = Timestamp.FromDateTime(new DateTime(2026, 12, 18, 9, 0, 0, DateTimeKind.Utc));
    private static readonly BusTopic _quote1842 = new("md.quote.1842");
    private static readonly Guid _feed = new("0190a5f0-0000-7000-8000-000000000001");

    [Fact]
    public void Frames_come_back_intact_while_the_ring_wraps_grows_and_shrinks()
    {
        // Given a topic fed and drained unevenly, with frames of every size, small and larger than its first storage
        var topic = new ReplayTopic(_quote1842);
        var kept = new Queue<long>();
        var sequence = 0L;
        for (var round = 0; round < 2_000; round++)
        {
            // When
            var additions = round % 7 == 0 ? 40 : 2;
            for (var addition = 0; addition < additions; addition++)
            {
                sequence++;
                Append(topic, sequence);
                kept.Enqueue(sequence);
            }

            var removals = round % 11 == 0 ? kept.Count : round % 3;
            for (var removal = 0; removal < removals && kept.Count > 0; removal++)
            {
                Assert.Equal(kept.Dequeue(), topic.RemoveOldest().Sequence);
            }

            // Then every frame kept reads back as it was written
            Assert.Equal(kept.Count, topic.Count);
            var index = 0;
            foreach (var expected in kept)
            {
                var entry = topic.At(index++);
                var frame = BusFrameCodec.Read(topic.CopyOf(entry));
                Assert.Equal(expected, frame.Envelope.Sequence);
                Assert.Equal(PayloadOf(expected), frame.Payload.ToArray());
            }
        }
    }

    [Fact]
    public void Oldest_is_the_first_event_still_kept()
    {
        // Given
        var topic = new ReplayTopic(_quote1842);
        Append(topic, 1);
        Append(topic, 2);

        // When
        topic.RemoveOldest();

        // Then
        Assert.Equal(2, topic.Oldest.Sequence);
        Assert.Equal(2, topic.Oldest.Position);
    }

    private static void Append(ReplayTopic topic, long sequence)
    {
        var frame = new BusFrame(BusEnvelope.Event(new MessageTypeId(100), _quote1842, _feed, sequence, _start), PayloadOf(sequence));
        topic.Append(frame, sequence, _start, BusFrameCodec.GetSize(frame));
    }

    /// <summary>A payload of a size that varies with the sequence, up to 6 KB, filled with a pattern of its own.</summary>
    private static byte[] PayloadOf(long sequence)
    {
        var size = sequence % 97 == 0 ? 6_000 : (int)(sequence * 37 % 300);
        var payload = new byte[size];
        for (var index = 0; index < size; index++)
        {
            payload[index] = (byte)(sequence + index);
        }

        return payload;
    }
}
