using Njord.Contracts.MarketData;
using Njord.Domain.Instruments;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using Njord.Serialization;

namespace Njord.Contracts.Tests.MarketData;

public sealed class MarketDataMessageTests
{
    private static readonly Timestamp _time = Timestamp.FromDateTime(new DateTime(2026, 12, 18, 14, 30, 0, DateTimeKind.Utc));

    [Fact]
    public void Quote_update_round_trips_in_44_bytes()
    {
        // Given
        var quote = Quote();
        var buffer = new byte[quote.GetSerializedSize()];

        // When
        BusPayload.Write(buffer, quote);
        var copy = BusPayload.Read<QuoteUpdate>(buffer);

        // Then
        Assert.Equal(44, buffer.Length);
        Assert.Equal(quote, copy);
    }

    [Fact]
    public void Quote_update_is_written_and_read_without_allocation()
    {
        // Given
        var quote = Quote();
        Span<byte> buffer = stackalloc byte[64];
        WriteAndRead(buffer, quote);

        // When
        var before = GC.GetAllocatedBytesForCurrentThread();
        var copy = WriteAndRead(buffer, quote);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        // Then
        Assert.Equal(0, allocated);
        Assert.Equal(quote, copy);
    }

    [Fact]
    public void Book_snapshot_round_trips_with_its_levels()
    {
        // Given
        var book = new BookSnapshot(
            new InstrumentId(1842),
            _time,
            [Level(5_000.25m, 12m, 3), Level(5_000m, 40m, 9)],
            [Level(5_000.5m, 7m, 2)]);
        var buffer = new byte[book.GetSerializedSize()];

        // When
        BusPayload.Write(buffer, book);
        var copy = BusPayload.Read<BookSnapshot>(buffer);

        // Then
        Assert.Equal(book.Instrument, copy.Instrument);
        Assert.Equal(book.Time, copy.Time);
        Assert.Equal(book.Bids, copy.Bids);
        Assert.Equal(book.Asks, copy.Asks);
    }

    [Fact]
    public void Catalog_lists_the_market_data_messages_with_their_declared_identifiers()
    {
        // When
        var messages = BusContractCatalog.Messages.ToDictionary(message => message.Name, message => message.MessageType);

        // Then
        Assert.Equal(new MessageTypeId(BusMessageTypeIds.QuoteUpdate), messages[typeof(QuoteUpdate).FullName!]);
        Assert.Equal(new MessageTypeId(BusMessageTypeIds.BookSnapshot), messages[typeof(BookSnapshot).FullName!]);
        Assert.Equal(QuoteUpdate.MessageType, messages[typeof(QuoteUpdate).FullName!]);
    }

    private static QuoteUpdate Quote()
        => new(
            new InstrumentId(1842),
            _time,
            Price.FromDecimal(5_000.25m),
            Quantity.FromDecimal(12m),
            Price.FromDecimal(5_000.5m),
            Quantity.FromDecimal(7m));

    private static BookLevel Level(decimal price, decimal quantity, int orders)
        => new(Price.FromDecimal(price), Quantity.FromDecimal(quantity), orders);

    private static QuoteUpdate WriteAndRead(Span<byte> buffer, QuoteUpdate quote)
    {
        var written = BusPayload.Write(buffer, quote);
        return BusPayload.Read<QuoteUpdate>(buffer[..written]);
    }
}
