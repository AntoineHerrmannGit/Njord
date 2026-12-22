using Njord.Domain.Instruments;
using Njord.Domain.MarketData;

namespace Njord.Data.Sources;

/// <summary>
/// The code under which a data provider knows an instrument on a day, such as the ticker <c>AAPL</c>. Codes are dated:
/// a ticker can change, or go to another company. Served by the instrument reference (<c>Njord.Reference</c>, DATA-09).
/// </summary>
public interface IProviderCodes
{
    /// <summary>The code and the class of <paramref name="instrument"/> at <paramref name="source"/> on <paramref name="day"/>; null if none.</summary>
    Task<ProviderCode?> FindCodeAsync(InstrumentId instrument, DataSource source, DateOnly day, CancellationToken cancellationToken);
}
