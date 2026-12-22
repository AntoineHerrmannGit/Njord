using Njord.Domain.Instruments;

namespace Njord.Data.Sources;

/// <summary>
/// The code of an instrument at a data provider, with the class of the instrument: a provider may serve each class from
/// its own endpoints, and the code alone does not always tell the class (<c>ESH7</c> is a future, <c>AAPL</c> a share).
/// </summary>
/// <param name="Value">The code, such as <c>AAPL</c>.</param>
/// <param name="InstrumentClass">The class of the instrument, or <see cref="NjordSymbolClass.None"/> when it has no Njord symbol that day.</param>
public sealed record ProviderCode(string Value, NjordSymbolClass InstrumentClass);
