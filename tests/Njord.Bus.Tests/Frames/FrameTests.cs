using Njord.Bus.Frames;
using Njord.Bus.Topics;
using Njord.Domain.Time;
using Njord.Serialization;

namespace Njord.Bus.Tests.Frames;

public sealed class FrameTests
{
    private static readonly MessageTypeId _type = new(100);
    private static readonly BusTopic _topic = new("md.quote.1842");
    private static readonly BusTopic _inbox = new("_inbox.client1");
    private static readonly Timestamp _sentAt = new(1_766_048_400_000_000_000);
    private static readonly Guid _id = new("0f8fad5b-d9cb-469f-a165-70867728950e");
    private static readonly Guid _producer = new("0190a5f0-0000-7000-8000-000000000001");

    public static TheoryData<string> Kinds
        => ["event", "command", "request", "reply"];

    [Theory]
    [MemberData(nameof(Kinds))]
    public void Frame_of_every_kind_round_trips(string kind)
    {
        // Given
        var frame = new BusFrame(Envelope(kind), new byte[] { 1, 2, 3 });
        var bytes = new byte[BusFrameCodec.GetSize(frame)];

        // When
        var written = BusFrameCodec.Write(bytes, frame);
        var copy = BusFrameCodec.Read(bytes);

        // Then
        Assert.Equal(bytes.Length, written);
        Assert.Equal(frame.Envelope, copy.Envelope);
        Assert.Equal(new byte[] { 1, 2, 3 }, copy.Payload.ToArray());
    }

    [Fact]
    public void Payload_read_from_bytes_is_a_slice_not_a_copy()
    {
        // Given
        var frame = new BusFrame(Envelope("event"), new byte[] { 7 });
        var bytes = new byte[BusFrameCodec.GetSize(frame)];
        BusFrameCodec.Write(bytes, frame);

        // When
        var copy = BusFrameCodec.Read(bytes);
        bytes[^1] = 8;

        // Then
        Assert.Equal(8, copy.Payload.Span[0]);
    }

    [Fact]
    public void Unknown_message_kind_is_rejected()
    {
        // Given
        var frame = new BusFrame(Envelope("event"), ReadOnlyMemory<byte>.Empty);
        var bytes = new byte[BusFrameCodec.GetSize(frame)];
        BusFrameCodec.Write(bytes, frame);
        bytes[2] = 9;

        // When / Then
        Assert.Throws<InvalidDataException>(() => BusFrameCodec.Read(bytes));
    }

    [Fact]
    public void Envelope_without_the_fields_of_its_kind_is_rejected()
    {
        // When / Then
        Assert.Throws<ArgumentOutOfRangeException>(() => BusEnvelope.Event(_type, _topic, _producer, 0, _sentAt));
        Assert.Throws<ArgumentException>(() => BusEnvelope.Request(_type, _topic, Guid.Empty, _inbox, _sentAt));
        Assert.Throws<ArgumentException>(() => BusEnvelope.Command(_type, _topic, _id, BusTopic.None, _sentAt));
        Assert.Throws<ArgumentException>(() => BusEnvelope.Reply(_type, _inbox, Guid.Empty, _sentAt));
        Assert.Throws<ArgumentException>(() => BusEnvelope.Event(MessageTypeId.None, _topic, _producer, 1, _sentAt));
        Assert.Throws<ArgumentException>(() => BusEnvelope.Event(_type, BusTopic.None, _producer, 1, _sentAt));
    }

    private static BusEnvelope Envelope(string kind)
        => kind switch
        {
            "event" => BusEnvelope.Event(_type, _topic, _producer, 42, _sentAt),
            "command" => BusEnvelope.Command(_type, _topic, _id, _inbox, _sentAt),
            "request" => BusEnvelope.Request(_type, _topic, _id, _inbox, _sentAt),
            _ => BusEnvelope.Reply(_type, _inbox, _id, _sentAt),
        };
}
