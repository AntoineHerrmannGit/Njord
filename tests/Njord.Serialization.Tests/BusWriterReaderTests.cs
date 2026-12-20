namespace Njord.Serialization.Tests;

public sealed class BusWriterReaderTests
{
    [Fact]
    public void Integers_are_written_little_endian_with_fixed_width()
    {
        // Given
        var buffer = new byte[BusSize.FourBytes + BusSize.TwoBytes];
        var writer = new BusWriter(buffer);

        // When
        writer.WriteInt32(0x01020304);
        writer.WriteUInt16(0x0506);

        // Then
        Assert.Equal(new byte[] { 0x04, 0x03, 0x02, 0x01, 0x06, 0x05 }, buffer);
        Assert.Equal(6, writer.Written);
    }

    [Fact]
    public void String_is_written_as_utf8_bytes_after_their_length()
    {
        // Given
        const string text = "€1";
        var buffer = new byte[BusSize.OfString(text)];
        var writer = new BusWriter(buffer);

        // When
        writer.WriteString(text);
        var reader = new BusReader(buffer);

        // Then
        Assert.Equal(new byte[] { 4, 0, 0, 0, 0xE2, 0x82, 0xAC, (byte)'1' }, buffer);
        Assert.Equal(text, reader.ReadString());
        Assert.Equal(0, reader.Remaining);
    }

    [Fact]
    public void Null_string_is_written_as_length_minus_one()
    {
        // Given
        var buffer = new byte[BusSize.OfNullableString(null)];
        var writer = new BusWriter(buffer);

        // When
        writer.WriteNullableString(null);
        var reader = new BusReader(buffer);

        // Then
        Assert.Equal(new byte[] { 0xFF, 0xFF, 0xFF, 0xFF }, buffer);
        Assert.Null(reader.ReadNullableString());
    }

    [Fact]
    public void Null_string_in_a_non_nullable_field_is_rejected()
    {
        // Given
        byte[] buffer = [0xFF, 0xFF, 0xFF, 0xFF];

        // When / Then
        Assert.Throws<InvalidDataException>(() => new BusReader(buffer).ReadString());
    }

    [Fact]
    public void Truncated_data_is_rejected()
    {
        // Given
        byte[] buffer = [1, 2, 3];

        // When / Then
        Assert.Throws<InvalidDataException>(() => new BusReader(buffer).ReadInt32());
    }

    [Fact]
    public void Boolean_other_than_zero_or_one_is_rejected()
    {
        // Given
        byte[] buffer = [2];

        // When / Then
        Assert.Throws<InvalidDataException>(() => new BusReader(buffer).ReadBoolean());
    }

    [Fact]
    public void Count_larger_than_the_remaining_bytes_is_rejected_before_any_allocation()
    {
        // Given a count of one billion items followed by four bytes
        byte[] buffer = [0x00, 0xCA, 0x9A, 0x3B, 0, 0, 0, 0];

        // When / Then
        Assert.Throws<InvalidDataException>(() => new BusReader(buffer).ReadCount(minimumItemSize: 1));
    }

    [Fact]
    public void Invalid_date_and_decimal_are_rejected()
    {
        // Given
        byte[] negativeDay = [0xFF, 0xFF, 0xFF, 0xFF];
        byte[] invalidDecimal = [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0xFF, 0xFF, 0xFF, 0xFF];

        // When / Then
        Assert.Throws<InvalidDataException>(() => new BusReader(negativeDay).ReadDate());
        Assert.Throws<InvalidDataException>(() => new BusReader(invalidDecimal).ReadDecimal());
    }

    [Fact]
    public void Writing_past_the_buffer_is_a_bug()
    {
        // Given
        var buffer = new byte[2];

        // When / Then
        Assert.Throws<InvalidOperationException>(() => new BusWriter(buffer).WriteInt32(1));
    }

    [Fact]
    public void Wide_and_temporal_values_round_trip()
    {
        // Given
        var buffer = new byte[64];
        var writer = new BusWriter(buffer);

        // When
        writer.WriteInt128(Int128.MinValue);
        writer.WriteDecimal(-79_228_162_514_264_337_593_543_950_335m);
        writer.WriteDate(DateOnly.MaxValue);
        writer.WriteTime(TimeOnly.MaxValue);
        writer.WriteTimeSpan(TimeSpan.MinValue);
        var reader = new BusReader(buffer.AsSpan(0, writer.Written));

        // Then
        Assert.Equal(Int128.MinValue, reader.ReadInt128());
        Assert.Equal(-79_228_162_514_264_337_593_543_950_335m, reader.ReadDecimal());
        Assert.Equal(DateOnly.MaxValue, reader.ReadDate());
        Assert.Equal(TimeOnly.MaxValue, reader.ReadTime());
        Assert.Equal(TimeSpan.MinValue, reader.ReadTimeSpan());
        Assert.Equal(0, reader.Remaining);
    }
}
