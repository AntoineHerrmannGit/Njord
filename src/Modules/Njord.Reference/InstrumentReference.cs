using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Reference;

/// <summary>
/// The instrument reference of the process (DATA-09): resolves Njord symbols and provider codes on a day, searches
/// instruments, registers new instruments and identifiers, and merges what a provider describes. A symbol, or a code of
/// a scheme, designates at most one instrument at a date; identities are given in order and never reused. Loaded from
/// its store when first needed, indexed in memory, and saved after each change; the Host is its only writer.
/// </summary>
public sealed class InstrumentReference : IInstrumentResolver, IDisposable
{
    private readonly IReferenceDataStore _store;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private ReferenceIndex? _index;

    /// <summary>Creates the reference over <paramref name="store"/>; nothing is read before the first question.</summary>
    public InstrumentReference(IReferenceDataStore store)
    {
        _store = store;
    }

    /// <summary>Releases the gate of the changes.</summary>
    public void Dispose()
        => _gate.Dispose();

    #region Resolving symbols and codes

    /// <inheritdoc />
    public async Task<InstrumentId?> ResolveAsync(NjordSymbol symbol, DateOnly day, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(symbol);
        var index = await IndexAsync(cancellationToken).ConfigureAwait(false);
        var start = DayRange.StartOf(day);
        foreach (var mapping in index.MappingsOf(symbol.ToIdentifier()))
        {
            if (mapping.AppliesAt(start))
            {
                return mapping.Instrument;
            }
        }

        return null;
    }

    /// <summary>
    /// The instrument whose Njord symbol was <paramref name="symbol"/> on <paramref name="day"/>, or why there is none:
    /// never imported, or a symbol of other days.
    /// </summary>
    public async Task<SymbolLookup> LookUpAsync(NjordSymbol symbol, DateOnly day, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(symbol);
        var index = await IndexAsync(cancellationToken).ConfigureAwait(false);
        var start = DayRange.StartOf(day);
        var otherDays = new List<string>();
        foreach (var mapping in index.MappingsOf(symbol.ToIdentifier()))
        {
            if (mapping.AppliesAt(start))
            {
                return SymbolLookup.Found(index.Find(mapping.Instrument)!);
            }

            var first = DayRange.DayOf(mapping.Validity.From);
            var last = InstrumentPeriods.LastDayOf(mapping.Validity);
            otherDays.Add(last is null ? $"from {first:yyyy-MM-dd} on" : $"from {first:yyyy-MM-dd} to {last:yyyy-MM-dd}");
        }

        if (otherDays.Count == 0)
        {
            return SymbolLookup.NotFound($"{symbol} is not in the instrument reference: import it first.");
        }

        return SymbolLookup.NotFound(
            $"{symbol} designated no instrument on {day:yyyy-MM-dd}, only {string.Join(" and ", otherDays)}: give one of these days with the symbol.");
    }

    /// <inheritdoc />
    public async Task<NjordSymbol?> FindSymbolAsync(InstrumentId instrument, DateOnly day, CancellationToken cancellationToken)
    {
        var entry = await FindEntryAsync(instrument, cancellationToken).ConfigureAwait(false);
        return entry?.SymbolOn(day);
    }

    /// <inheritdoc />
    public async Task<string?> FindCodeAsync(InstrumentId instrument, IdentifierScheme scheme, DateOnly day, CancellationToken cancellationToken)
    {
        var entry = await FindEntryAsync(instrument, cancellationToken).ConfigureAwait(false);
        return entry?.ValueOn(scheme, day);
    }

    /// <summary>The entry of <paramref name="instrument"/>; null if the reference does not know it.</summary>
    public async Task<InstrumentEntry?> FindEntryAsync(InstrumentId instrument, CancellationToken cancellationToken)
    {
        var index = await IndexAsync(cancellationToken).ConfigureAwait(false);
        return index.Find(instrument);
    }

    #endregion

    #region Searching instruments

    /// <inheritdoc />
    public async Task<IReadOnlyList<FoundInstrument>> SearchAsync(string text, DateOnly day, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(text);
        var wanted = text.Trim();
        if (wanted.Length == 0)
        {
            return [];
        }

        var byCode = new List<FoundInstrument>();
        var byName = new List<FoundInstrument>();
        var start = DayRange.StartOf(day);
        var index = await IndexAsync(cancellationToken).ConfigureAwait(false);
        foreach (var entry in index.Entries)
        {
            var symbol = entry.SymbolOn(day);
            if (symbol is null)
            {
                continue;
            }

            var found = new FoundInstrument(entry.Id, symbol, entry.Name);
            if (entry.Identifiers.Any(mapping => mapping.AppliesAt(start) && string.Equals(mapping.Identifier.Value, wanted, StringComparison.OrdinalIgnoreCase)))
            {
                byCode.Add(found);
            }
            else if (entry.Name.Contains(wanted, StringComparison.OrdinalIgnoreCase))
            {
                byName.Add(found);
            }
        }

        return byCode.OrderBy(found => found.Symbol.Text, StringComparer.Ordinal)
            .Concat(byName.OrderBy(found => found.Symbol.Text, StringComparer.Ordinal))
            .ToList();
    }

    #endregion

    #region Registering instruments

    /// <summary>
    /// Registers a new instrument named <paramref name="name"/>, with <paramref name="symbol"/> and
    /// <paramref name="codes"/> from <paramref name="since"/>; refused when the symbol or a code already designates
    /// another instrument from that day on, or when two codes share a scheme.
    /// </summary>
    public async Task<RegistrationResult> RegisterAsync(
        string name, NjordSymbol symbol, DateOnly since, IReadOnlyList<InstrumentIdentifier> codes, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(symbol);
        ArgumentNullException.ThrowIfNull(codes);
        var identifiers = new List<InstrumentIdentifier> { symbol.ToIdentifier() };
        identifiers.AddRange(codes);
        if (identifiers.GroupBy(identifier => identifier.Scheme).Any(scheme => scheme.Count() > 1))
        {
            return RegistrationResult.Refused($"{symbol}: two identifiers of the same scheme.");
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var index = await LoadedIndexAsync(cancellationToken).ConfigureAwait(false);
            var taken = FindTaken(index, identifiers, since, InstrumentId.None);
            if (taken is not null)
            {
                return RegistrationResult.Refused(taken);
            }

            var id = new InstrumentId(index.HighestId + 1);
            var start = ValidityPeriod.Since(DayRange.StartOf(since));
            var mappings = identifiers.Select(identifier => new IdentifierMapping(id, identifier, start)).ToList();
            await SaveAsync([.. index.Entries, new InstrumentEntry(id, name, mappings)], cancellationToken).ConfigureAwait(false);
            return RegistrationResult.Done(id);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// Gives <paramref name="instrument"/> the identifier <paramref name="identifier"/> from <paramref name="since"/>,
    /// such as a new ticker or its code at another provider; the value it had in that scheme ends that day. Refused
    /// when the instrument is unknown, when the identifier designates another instrument from that day on, or when the
    /// scheme already has a value starting on or after that day.
    /// </summary>
    public async Task<RegistrationResult> AddIdentifierAsync(
        InstrumentId instrument, InstrumentIdentifier identifier, DateOnly since, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(identifier);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var index = await LoadedIndexAsync(cancellationToken).ConfigureAwait(false);
            var entry = index.Find(instrument);
            if (entry is null)
            {
                return RegistrationResult.Refused($"The reference has no instrument {instrument}.");
            }

            var taken = FindTaken(index, [identifier], since, instrument);
            if (taken is not null)
            {
                return RegistrationResult.Refused(taken);
            }

            var start = DayRange.StartOf(since);
            if (entry.Identifiers.Any(mapping => mapping.Identifier.Scheme == identifier.Scheme && mapping.Validity.From >= start))
            {
                return RegistrationResult.Refused($"{instrument} already has a {identifier.Scheme} value from {since} or later.");
            }

            var changed = index.Entries.Select(candidate => candidate.Id == instrument ? candidate.With(identifier, since) : candidate).ToList();
            await SaveAsync(changed, cancellationToken).ConfigureAwait(false);
            return RegistrationResult.Done(instrument);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// Merges what a provider described, all at once and saved once: a new instrument for each description none of
    /// whose identifiers is taken, the missing schemes added to a known instrument, a refusal when the identifiers
    /// designate several instruments.
    /// </summary>
    public async Task<IReadOnlyList<ImportedInstrument>> MergeAsync(IReadOnlyList<InstrumentDescription> descriptions, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(descriptions);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var merge = new ReferenceMerge(await LoadedIndexAsync(cancellationToken).ConfigureAwait(false));
            var outcomes = descriptions.Select(merge.Add).ToList();
            if (merge.HasChanged)
            {
                await SaveAsync(merge.Entries, cancellationToken).ConfigureAwait(false);
            }

            return outcomes;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Why one of <paramref name="identifiers"/> is taken from <paramref name="since"/> on by another instrument than <paramref name="owner"/>; null if none is.</summary>
    private static string? FindTaken(ReferenceIndex index, IReadOnlyList<InstrumentIdentifier> identifiers, DateOnly since, InstrumentId owner)
    {
        var wanted = ValidityPeriod.Since(DayRange.StartOf(since));
        foreach (var identifier in identifiers)
        {
            foreach (var mapping in index.MappingsOf(identifier))
            {
                if (mapping.Instrument != owner && mapping.Validity.Overlaps(wanted))
                {
                    var holder = index.Find(mapping.Instrument)!;
                    return $"{identifier} already designates {holder.Id} ({holder.Name}) from {since} on.";
                }
            }
        }

        return null;
    }

    private async Task SaveAsync(IReadOnlyList<InstrumentEntry> entries, CancellationToken cancellationToken)
    {
        await _store.SaveAsync(entries, cancellationToken).ConfigureAwait(false);
        _index = new ReferenceIndex(entries);
    }

    #endregion

    /// <summary>The index, read from the store the first time.</summary>
    private async Task<ReferenceIndex> IndexAsync(CancellationToken cancellationToken)
    {
        var index = _index;
        if (index is not null)
        {
            return index;
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await LoadedIndexAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>The index, read from the store if not yet; the gate is held.</summary>
    /// <exception cref="InvalidDataException">What the store holds breaks the rules of the reference.</exception>
    private async Task<ReferenceIndex> LoadedIndexAsync(CancellationToken cancellationToken)
    {
        if (_index is not null)
        {
            return _index;
        }

        var entries = await _store.LoadAsync(cancellationToken).ConfigureAwait(false);
        var error = ReferenceConsistency.FindError(entries);
        if (error is not null)
        {
            throw new InvalidDataException($"The instrument reference is inconsistent: {error}");
        }

        _index = new ReferenceIndex(entries);
        return _index;
    }
}
