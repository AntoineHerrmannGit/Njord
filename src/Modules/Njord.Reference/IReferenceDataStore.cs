namespace Njord.Reference;

/// <summary>Where the reference is kept between two runs, such as files of the data folder.</summary>
public interface IReferenceDataStore
{
    /// <summary>Every instrument of the reference; none when nothing was ever saved.</summary>
    Task<IReadOnlyList<InstrumentEntry>> LoadAsync(CancellationToken cancellationToken);

    /// <summary>Replaces the reference kept with <paramref name="entries"/>, all or nothing.</summary>
    Task SaveAsync(IReadOnlyList<InstrumentEntry> entries, CancellationToken cancellationToken);
}
