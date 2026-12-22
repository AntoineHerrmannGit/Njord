using Njord.Serialization;

namespace Njord.Contracts.Reference;

/// <summary>
/// Request to the Host: the instruments with a symbol or a code equal to <paramref name="Text"/>, such as <c>SPX</c> or
/// <c>I:SPX</c>, then those whose name contains it. For screens; strategies and commands name instruments by their
/// Njord symbol. Answered by <see cref="InstrumentSearchResult"/>.
/// </summary>
/// <param name="Text">The text to look for, case ignored.</param>
/// <param name="Day">The day of the symbols and codes; null for today.</param>
/// <param name="MaximumCount">The most instruments to return; the Host returns no more than <see cref="LargestCount"/>.</param>
[BusMessage(BusMessageTypeIds.SearchInstruments)]
public sealed partial record SearchInstruments(string Text, DateOnly? Day, int MaximumCount)
{
    /// <summary>The most instruments an answer holds: a chain of options alone may have thousands.</summary>
    public const int LargestCount = 1_000;
}
