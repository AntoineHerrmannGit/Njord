using Njord.Domain.Instruments;
using Njord.Domain.MarketData;

namespace Njord.Data.Sources;

/// <summary>The code under which a source knows an instrument.</summary>
/// <param name="Source">The source.</param>
/// <param name="Instrument">The instrument.</param>
/// <param name="Code">Its code at the source, such as the ticker <c>AAPL</c>.</param>
public sealed record ProviderCode(DataSource Source, InstrumentId Instrument, string Code);
