using System.Collections.Concurrent;
using Njord.Domain.Instruments;

namespace Njord.Reference.CorporateActions;

/// <summary>Corporate actions kept in memory only: for tests, and for tools that need no persistence.</summary>
public sealed class InMemoryCorporateActionStore : ICorporateActionStore
{
    private readonly ConcurrentDictionary<InstrumentId, CorporateActionBook> _books = new();

    /// <inheritdoc />
    public Task<CorporateActionBook> LoadAsync(InstrumentId instrument, CancellationToken cancellationToken)
        => Task.FromResult(_books.GetValueOrDefault(instrument) ?? CorporateActionBook.Empty(instrument));

    /// <inheritdoc />
    public Task SaveAsync(CorporateActionBook book, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(book);
        _books[book.Instrument] = book;
        return Task.CompletedTask;
    }
}
