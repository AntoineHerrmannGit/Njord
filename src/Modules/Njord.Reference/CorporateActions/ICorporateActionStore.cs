using Njord.Domain.Instruments;

namespace Njord.Reference.CorporateActions;

/// <summary>
/// Where the corporate actions are kept between two runs, one book per instrument, such as files of the data folder.
/// The Host writes them; any process reads them.
/// </summary>
public interface ICorporateActionStore
{
    /// <summary>The book of <paramref name="instrument"/>; an empty one when nothing was ever saved.</summary>
    Task<CorporateActionBook> LoadAsync(InstrumentId instrument, CancellationToken cancellationToken);

    /// <summary>Replaces the book of its instrument with <paramref name="book"/>, all or nothing.</summary>
    Task SaveAsync(CorporateActionBook book, CancellationToken cancellationToken);
}
