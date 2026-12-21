namespace Njord.Reference;

/// <summary>A reference kept in memory only: for tests, and for tools that need no persistence.</summary>
public sealed class InMemoryReferenceDataStore : IReferenceDataStore
{
    private readonly Lock _lock = new();
    private IReadOnlyList<InstrumentEntry> _entries;

    /// <summary>Creates an empty store.</summary>
    public InMemoryReferenceDataStore()
        : this([])
    {
    }

    /// <summary>Creates a store that already holds <paramref name="entries"/>.</summary>
    public InMemoryReferenceDataStore(IReadOnlyList<InstrumentEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        _entries = entries.ToList();
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<InstrumentEntry>> LoadAsync(CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            return Task.FromResult(_entries);
        }
    }

    /// <inheritdoc />
    public Task SaveAsync(IReadOnlyList<InstrumentEntry> entries, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(entries);
        lock (_lock)
        {
            _entries = entries.ToList();
        }

        return Task.CompletedTask;
    }
}
