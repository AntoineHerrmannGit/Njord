namespace Njord.Reference.Tests;

/// <summary>A reference kept in memory that counts how many times it was saved.</summary>
internal sealed class CountingReferenceDataStore : IReferenceDataStore
{
    private readonly InMemoryReferenceDataStore _inner;

    public CountingReferenceDataStore(IReadOnlyList<InstrumentEntry> entries)
    {
        _inner = new InMemoryReferenceDataStore(entries);
    }

    public int Saves { get; private set; }

    public Task<IReadOnlyList<InstrumentEntry>> LoadAsync(CancellationToken cancellationToken)
        => _inner.LoadAsync(cancellationToken);

    public Task SaveAsync(IReadOnlyList<InstrumentEntry> entries, CancellationToken cancellationToken)
    {
        Saves++;
        return _inner.SaveAsync(entries, cancellationToken);
    }
}
