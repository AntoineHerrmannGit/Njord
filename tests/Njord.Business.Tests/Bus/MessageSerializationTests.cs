using Njord.Contracts;
using Njord.Contracts.MarketData;
using Njord.Domain.Instruments;
using Njord.Domain.Numerics;
using Njord.Domain.Time;
using Njord.Serialization;

namespace Njord.Business.Tests.Bus;

/// <summary>
/// A message written by one process is read identically by another: the serializers are generated from the
/// contracts at build time, prices and quantities stay exact fixed-point values, and every process of an installation
/// shares the same contract fingerprint.
/// </summary>
public sealed class MessageSerializationTests
{
    private static readonly Timestamp _close = Timestamp.FromDateTime(new DateTime(2026, 12, 18, 21, 0, 0, DateTimeKind.Utc));

    [Fact]
    public void Quote_published_by_one_process_is_read_identically_by_another()
    {
        // Given the live process quotes an instrument at 5 000.25 / 5 000.50
        var quote = new QuoteUpdate(
            new InstrumentId(1842),
            _close,
            Price.FromDecimal(5_000.25m),
            Quantity.FromDecimal(12m),
            Price.FromDecimal(5_000.5m),
            Quantity.FromDecimal(7m));

        // When it is serialized into a payload and the display process reads that payload
        var payload = new byte[BusPayload.GetSize(quote)];
        BusPayload.Write(payload, quote);
        var received = BusPayload.Read<QuoteUpdate>(payload);

        // Then the display shows exactly the same prices and quantities, to the last fixed-point digit
        Assert.Equal(quote, received);
        Assert.Equal(5_000.25m, received.Bid.ToDecimal());
    }

    [Fact]
    public void Order_book_keeps_its_levels_in_order()
    {
        // Given a book with two bid levels, best first, and one ask level
        var book = new BookSnapshot(
            new InstrumentId(1842),
            _close,
            [new BookLevel(Price.FromDecimal(5_000.25m), Quantity.FromDecimal(12m), 3), new BookLevel(Price.FromDecimal(5_000m), Quantity.FromDecimal(40m), 9)],
            [new BookLevel(Price.FromDecimal(5_000.5m), Quantity.FromDecimal(7m), 2)]);

        // When it crosses the bus
        var payload = new byte[BusPayload.GetSize(book)];
        BusPayload.Write(payload, book);
        var received = BusPayload.Read<BookSnapshot>(payload);

        // Then the levels arrive in the same order
        Assert.Equal(book.Bids, received.Bids);
        Assert.Equal(book.Asks, received.Asks);
    }

    [Fact]
    public void Every_message_type_has_its_own_identifier()
    {
        // When the catalog of the contracts is read
        var identifiers = BusContractCatalog.Messages.Select(message => message.MessageType).ToList();

        // Then no identifier is shared, and the contracts have a fingerprint to compare at connection
        Assert.Equal(identifiers.Count, identifiers.Distinct().Count());
        Assert.NotEqual(0UL, BusContractCatalog.Fingerprint);
    }
}
