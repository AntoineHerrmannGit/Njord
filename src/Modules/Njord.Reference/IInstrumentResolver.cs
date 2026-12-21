using Njord.Domain.Instruments;

namespace Njord.Reference;

/// <summary>
/// Answers what a symbol or a code designates on a day, from the reference. Strategies, commands and stored data name
/// instruments by their Njord symbol only; the search, for screens, also finds them by any code and by name.
/// </summary>
public interface IInstrumentResolver
{
    /// <summary>The instrument whose Njord symbol was <paramref name="symbol"/> on <paramref name="day"/>; null if none.</summary>
    Task<InstrumentId?> ResolveAsync(NjordSymbol symbol, DateOnly day, CancellationToken cancellationToken);

    /// <summary>The Njord symbol of <paramref name="instrument"/> on <paramref name="day"/>; null if it had none.</summary>
    Task<NjordSymbol?> FindSymbolAsync(InstrumentId instrument, DateOnly day, CancellationToken cancellationToken);

    /// <summary>The value of <paramref name="scheme"/> for <paramref name="instrument"/> on <paramref name="day"/>, such as its code at a provider.</summary>
    Task<string?> FindCodeAsync(InstrumentId instrument, IdentifierScheme scheme, DateOnly day, CancellationToken cancellationToken);

    /// <summary>
    /// The instruments that, on <paramref name="day"/>, have <paramref name="text"/> as a symbol or a code in any scheme
    /// (case ignored), then those whose name contains it; each once, with its Njord symbol.
    /// </summary>
    Task<IReadOnlyList<FoundInstrument>> SearchAsync(string text, DateOnly day, CancellationToken cancellationToken);
}
