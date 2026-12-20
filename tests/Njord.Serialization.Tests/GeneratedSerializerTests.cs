using Njord.Serialization.Tests.Samples;

namespace Njord.Serialization.Tests;

public sealed class GeneratedSerializerTests
{
    #region Round trip

    [Fact]
    public void Message_with_every_kind_of_member_round_trips()
    {
        // Given
        var message = SampleMessages.EveryShape();

        // When
        var copy = RoundTrip(message);

        // Then every member is read back
        Assert.Equal(message.Name, copy.Name);
        Assert.Null(copy.Comment);
        Assert.Equal(message.Character, copy.Character);
        Assert.Equal(message.UnsignedWide, copy.UnsignedWide);
        Assert.Equal(message.Amount, copy.Amount);
        Assert.Equal(message.Optional, copy.Optional);
        Assert.Equal(message.MaybeLeg, copy.MaybeLeg);
        Assert.Equal(message.Legs, copy.Legs);
        Assert.Equal(message.Numbers, copy.Numbers);
        Assert.Equal(2, copy.Table[0].Count);
        Assert.Null(copy.Table[0][1]);
        Assert.Empty(copy.Table[1]);
        Assert.Equal(-20, copy.Position.Y);
        Assert.Equal(message.Ticker, copy.Ticker);
        Assert.Equal(message.Inner, copy.Inner);
        Assert.Equal(Serialize(message), Serialize(copy));
    }

    [Fact]
    public void Serialized_size_is_exact()
    {
        // Given
        var message = SampleMessages.EveryShape();
        var buffer = new byte[message.GetSerializedSize() + 16];

        // When
        var written = BusPayload.Write(buffer, message);

        // Then
        Assert.Equal(message.GetSerializedSize(), written);
    }

    [Fact]
    public void Message_without_members_is_empty()
    {
        // Given
        var heartbeat = new Heartbeat();

        // When / Then
        Assert.Equal(0, heartbeat.GetSerializedSize());
        Assert.Equal(heartbeat, BusPayload.Read<Heartbeat>([]));
    }

    [Fact]
    public void Absent_nullable_members_take_one_byte()
    {
        // Given
        var withLeg = SampleMessages.EveryShape();
        var withoutLeg = withLeg with { MaybeLeg = null, Optional = null };

        // When
        var saved = withLeg.GetSerializedSize() - withoutLeg.GetSerializedSize();

        // Then the leg (string "front", ratio, side, absent expiry) and the integer are gone, their flags remain
        Assert.Equal(BusSize.OfString("front") + BusSize.SixteenBytes + BusSize.OneByte + BusSize.OneByte + BusSize.FourBytes, saved);
        Assert.Equal(withoutLeg.MaybeLeg, RoundTrip(withoutLeg).MaybeLeg);
    }

    [Fact]
    public void Payload_longer_than_the_message_is_rejected()
    {
        // Given
        var payload = new byte[new PositionUpdate().GetSerializedSize() + 1];

        // When / Then
        Assert.Throws<InvalidDataException>(() => BusPayload.Read<PositionUpdate>(payload));
    }

    #endregion

    #region Performance

    [Fact]
    public void Fixed_size_struct_message_is_written_and_read_without_allocation()
    {
        // Given
        var message = new PositionUpdate(7, new Point(1, 2), Side.Buy);
        Span<byte> buffer = stackalloc byte[64];
        RoundTripInto(buffer, message);

        // When
        var before = GC.GetAllocatedBytesForCurrentThread();
        var copy = RoundTripInto(buffer, message);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        // Then
        Assert.Equal(0, allocated);
        Assert.Equal(25, message.GetSerializedSize());
        Assert.Equal(message.Sequence, copy.Sequence);
        Assert.Equal(message.Position.X, copy.Position.X);
    }

    #endregion

    #region Catalog

    [Fact]
    public void Catalog_lists_every_message_of_the_assembly_by_type_identifier()
    {
        // When
        var messages = BusContractCatalog.Messages;

        // Then
        Assert.Equal([new MessageTypeId(1), new MessageTypeId(2), new MessageTypeId(3)], messages.Select(message => message.MessageType));
        Assert.Equal(typeof(EveryShape).FullName, messages[0].Name);
        Assert.Equal(EveryShape.MessageType, messages[0].MessageType);
        Assert.NotEqual(0UL, BusContractCatalog.Fingerprint);
        Assert.Equal(new BusCatalogIdentity("Njord.Serialization.Tests", BusContractCatalog.Fingerprint), BusContractCatalog.Identity);
    }

    #endregion

    private static TMessage RoundTrip<TMessage>(TMessage message)
        where TMessage : IBusMessage<TMessage>
        => BusPayload.Read<TMessage>(Serialize(message));

    private static byte[] Serialize<TMessage>(TMessage message)
        where TMessage : IBusMessage<TMessage>
    {
        var buffer = new byte[BusPayload.GetSize(message)];
        BusPayload.Write(buffer, message);
        return buffer;
    }

    private static PositionUpdate RoundTripInto(Span<byte> buffer, PositionUpdate message)
    {
        var written = BusPayload.Write(buffer, message);
        return BusPayload.Read<PositionUpdate>(buffer[..written]);
    }
}
