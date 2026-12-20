using System.Buffers;
using System.IO.Pipelines;
using Njord.Bus.Frames;
using Njord.Bus.Routing;
using Njord.Bus.Sockets;
using Njord.Bus.Topics;
using Njord.Domain.Time;
using Njord.Serialization;

namespace Njord.Bus.Tests.Sockets;

public sealed class TransportCodecTests
{
    private static readonly Timestamp _now = Timestamp.FromDateTime(new DateTime(2026, 12, 18, 9, 0, 0, DateTimeKind.Utc));
    private static readonly BusFrame _frame = new(
        BusEnvelope.Event(new MessageTypeId(100), new BusTopic("md.quote.1842"), new Guid("0190a5f0-0000-7000-8000-000000001842"), 7, _now),
        new byte[] { 1, 2, 3, 4, 5 });

    #region Round trip

    [Fact]
    public void Every_kind_of_message_reads_back_as_written()
    {
        // Given one message of each opcode
        var route = new SubscriptionRoute(3, new TopicPattern("md.quote.*"), MessageKind.Event, new MessageTypeId(100));
        TransportMessage[] messages =
        [
            TransportMessage.Publish(_frame),
            TransportMessage.Deliver(42, _frame),
            TransportMessage.Subscribe(route),
            TransportMessage.Unsubscribe(3),
            TransportMessage.Flush(9),
            TransportMessage.Flushed(9),
            TransportMessage.Hello(TransportCodec.ProtocolVersion, TimeSpan.FromMinutes(1), new BusCatalogSet([new BusCatalogIdentity("Njord.Contracts", 0x8A53UL)])),
            TransportMessage.Welcome(TimeSpan.FromMinutes(30)),
            TransportMessage.Heartbeat(),
            TransportMessage.Rejected("The contracts differ."),
            TransportMessage.ReplayOf(5, new ReplayRequest(3, _now, OnlyListed: false, [new ReplayPosition(new ProducerTopic(_frame.Envelope.Producer, new BusTopic("md.quote.1842")), 41)])),
            TransportMessage.Replayed(5, [new BusGap(new BusTopic("md.quote.1842"), _frame.Envelope.Producer, 42, 57), BusGap.Anything]),
        ];

        foreach (var message in messages)
        {
            // When
            var buffer = new ReadOnlySequence<byte>(Encode(message));
            var isRead = TransportCodec.TryRead(ref buffer, out var read);

            // Then
            Assert.True(isRead);
            Assert.True(buffer.IsEmpty);
            Assert.Equal(message.Opcode, read.Opcode);
            Assert.Equal(message.SubscriptionId, read.SubscriptionId);
            Assert.Equal(message.FlushId, read.FlushId);
            Assert.Equal(message.Route, read.Route);
            Assert.Equal(message.ProtocolVersion, read.ProtocolVersion);
            Assert.Equal(message.DeadAfter, read.DeadAfter);
            Assert.Equal(message.Catalogs?.ToString(), read.Catalogs?.ToString());
            Assert.Equal(message.Reason, read.Reason);
            Assert.Equal(message.RequestId, read.RequestId);
            Assert.Equal(message.Replay?.SubscriptionId, read.Replay?.SubscriptionId);
            Assert.Equal(message.Replay?.Since, read.Replay?.Since);
            Assert.Equal(message.Replay?.OnlyListed, read.Replay?.OnlyListed);
            Assert.Equal(message.Replay?.Known, read.Replay?.Known);
            Assert.Equal(message.Gaps, read.Gaps);
            AssertSameFrame(message.Frame, read.Frame);
        }
    }

    [Fact]
    public async Task Messages_cut_into_small_pieces_by_the_stream_are_put_back_together()
    {
        // Given three messages, one larger than a buffer segment, arriving three bytes at a time
        var large = new BusFrame(_frame.Envelope, Enumerable.Range(0, 20_000).Select(index => (byte)index).ToArray());
        var bytes = Encode(TransportMessage.Publish(_frame))
            .Concat(Encode(TransportMessage.Deliver(5, large)))
            .Concat(Encode(TransportMessage.Flush(1)))
            .ToArray();
        var pipe = new Pipe();
        for (var offset = 0; offset < bytes.Length; offset += 3)
        {
            await pipe.Writer.WriteAsync(bytes.AsMemory(offset, Math.Min(3, bytes.Length - offset)), TestContext.Current.CancellationToken);
        }

        await pipe.Writer.CompleteAsync();

        // When the stream is read as the socket reads it
        var read = new List<TransportMessage>();
        while (true)
        {
            var result = await pipe.Reader.ReadAsync(TestContext.Current.CancellationToken);
            var buffer = result.Buffer;
            while (TransportCodec.TryRead(ref buffer, out var message))
            {
                read.Add(message);
            }

            pipe.Reader.AdvanceTo(buffer.Start, buffer.End);
            if (result.IsCompleted)
            {
                break;
            }
        }

        // Then the three messages come out whole, in order
        Assert.Equal([TransportOpcode.Publish, TransportOpcode.Deliver, TransportOpcode.Flush], read.Select(message => message.Opcode));
        AssertSameFrame(large, read[1].Frame);
    }

    [Fact]
    public void Incomplete_message_waits_for_more_bytes()
    {
        // Given every truncation of a message
        var bytes = Encode(TransportMessage.Deliver(42, _frame));
        for (var length = 0; length < bytes.Length; length++)
        {
            var buffer = new ReadOnlySequence<byte>(bytes, 0, length);

            // When / Then nothing is read, nothing consumed
            Assert.False(TransportCodec.TryRead(ref buffer, out _));
            Assert.Equal(length, buffer.Length);
        }
    }

    #endregion

    #region Corrupted stream

    [Theory]
    [InlineData(new byte[] { 0, 0, 0, 0 })]
    [InlineData(new byte[] { 0, 0, 0, 2 })]
    [InlineData(new byte[] { 1, 0, 0, 0, 99 })]
    [InlineData(new byte[] { 2, 0, 0, 0, 5, 1 })]
    [InlineData(new byte[] { 10, 0, 0, 0, 5, 1, 0, 0, 0, 0, 0, 0, 0, 0 })]
    public void Corrupted_stream_is_rejected(byte[] bytes)
    {
        // Given an impossible length, an unknown opcode, a truncated or overlong body
        var buffer = new ReadOnlySequence<byte>(bytes);

        // When / Then
        Assert.Throws<InvalidDataException>(() => TransportCodec.TryRead(ref buffer, out _));
    }

    [Fact]
    public void Subscription_with_an_invalid_pattern_is_rejected()
    {
        // Given a subscription whose pattern is altered on the way: a wildcard inside a segment
        var route = new SubscriptionRoute(3, new TopicPattern("md.quote.x"), MessageKind.Event, new MessageTypeId(100));
        var bytes = Encode(TransportMessage.Subscribe(route));
        bytes[^3] = (byte)'>';
        var buffer = new ReadOnlySequence<byte>(bytes);

        // When / Then
        Assert.Throws<InvalidDataException>(() => TransportCodec.TryRead(ref buffer, out _));
    }

    #endregion

    private static byte[] Encode(TransportMessage message)
    {
        var bytes = new byte[TransportCodec.GetSize(message)];
        Assert.Equal(bytes.Length, TransportCodec.Write(bytes, message));
        return bytes;
    }

    private static void AssertSameFrame(BusFrame? expected, BusFrame? actual)
    {
        if (expected == null)
        {
            Assert.Null(actual);
            return;
        }

        Assert.NotNull(actual);
        Assert.Equal(expected.Envelope, actual.Envelope);
        Assert.Equal(expected.Payload.ToArray(), actual.Payload.ToArray());
    }

    [Fact]
    public void Hello_of_another_protocol_version_keeps_only_its_version()
    {
        // Given a hello in a future version, whose layout may differ after the version
        var hello = TransportMessage.Hello((ushort)(TransportCodec.ProtocolVersion + 1), TimeSpan.FromMinutes(1), new BusCatalogSet([]));
        var bytes = new byte[TransportCodec.GetSize(hello)];
        TransportCodec.Write(bytes, hello);
        var buffer = new ReadOnlySequence<byte>(bytes);

        // When
        Assert.True(TransportCodec.TryRead(ref buffer, out var read));

        // Then the router can still say why it refuses it
        Assert.Equal(TransportOpcode.Hello, read.Opcode);
        Assert.Equal(TransportCodec.ProtocolVersion + 1, read.ProtocolVersion);
        Assert.Null(read.Catalogs);
    }

    [Fact]
    public void Welcome_asking_to_be_dead_after_no_silence_is_corrupted()
    {
        // Given
        var welcome = TransportMessage.Welcome(TimeSpan.Zero);
        var bytes = new byte[TransportCodec.GetSize(welcome)];
        TransportCodec.Write(bytes, welcome);
        var buffer = new ReadOnlySequence<byte>(bytes);

        // Then
        Assert.Throws<InvalidDataException>(() => TransportCodec.TryRead(ref buffer, out _));
    }
}
