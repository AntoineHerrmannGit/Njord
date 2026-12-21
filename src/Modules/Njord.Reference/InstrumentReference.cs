using Njord.Domain.Instruments;
using Njord.Domain.MarketData;
using Njord.Domain.Time;

namespace Njord.Reference;

/// <summary>
/// The instrument reference of the process (DATA-09): resolves Njord symbols and provider codes on a day, searches
/// instruments, and registers new instruments and identifiers. A symbol, or a code of a scheme, designates at most one
/// instrument at a date; identities are given in order and never reused. Loaded from its store when first needed, and
/// saved after each change; the Host is its only writer.
/// </summary>
public sealed class InstrumentReference : IInstrumentResolver, IDisposable
{
    private readonly IReferenceDataStore _store;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private IReadOnlyList<InstrumentEntry>? _entries;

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
        foreach (var entry in await EntriesAsync(cancellationToken).ConfigureAwait(false))
        {
            if (entry.ValueOn(IdentifierScheme.Njord, day) == symbol.Text)
            {
                return entry.Id;
            }
        }

        return null;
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
        foreach (var entry in await EntriesAsync(cancellationToken).ConfigureAwait(false))
        {
            if (entry.Id == instrument)
            {
                return entry;
            }
        }

        return null;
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
        foreach (var entry in await EntriesAsync(cancellationToken).ConfigureAwait(false))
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
            var entries = await LoadedEntriesAsync(cancellationToken).ConfigureAwait(false);
            var taken = FindTaken(entries, identifiers, since, InstrumentId.None);
            if (taken is not null)
            {
                return RegistrationResult.Refused(taken);
            }

            var id = NextId(entries);
            var start = ValidityPeriod.Since(DayRange.StartOf(since));
            var mappings = identifiers.Select(identifier => new IdentifierMapping(id, identifier, start)).ToList();
            await SaveAsync([.. entries, new InstrumentEntry(id, name, mappings)], cancellationToken).ConfigureAwait(false);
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
            var entries = await LoadedEntriesAsync(cancellationToken).ConfigureAwait(false);
            var entry = entries.FirstOrDefault(candidate => candidate.Id == instrument);
            if (entry is null)
            {
                return RegistrationResult.Refused($"The reference has no instrument {instrument}.");
            }

            var taken = FindTaken(entries, [identifier], since, instrument);
            if (taken is not null)
            {
                return RegistrationResult.Refused(taken);
            }

            var start = DayRange.StartOf(since);
            if (entry.Identifiers.Any(mapping => mapping.Identifier.Scheme == identifier.Scheme && mapping.Validity.From >= start))
            {
                return RegistrationResult.Refused($"{instrument} already has a {identifier.Scheme} value from {since} or later.");
            }

            var changed = entries.Select(candidate => candidate.Id == instrument ? candidate.With(identifier, since) : candidate).ToList();
            await SaveAsync(changed, cancellationToken).ConfigureAwait(false);
            return RegistrationResult.Done(instrument);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Why one of <paramref name="identifiers"/> is taken from <paramref name="since"/> on by another instrument than <paramref name="owner"/>; null if none is.</summary>
    private static string? FindTaken(IReadOnlyList<InstrumentEntry> entries, IReadOnlyList<InstrumentIdentifier> identifiers, DateOnly since, InstrumentId owner)
    {
        var wanted = ValidityPeriod.Since(DayRange.StartOf(since));
        foreach (var entry in entries)
        {
            if (entry.Id == owner)
            {
                continue;
            }

            foreach (var mapping in entry.Identifiers)
            {
                if (identifiers.Contains(mapping.Identifier) && mapping.Validity.Overlaps(wanted))
                {
                    return $"{mapping.Identifier} already designates {entry.Id} ({entry.Name}) from {since} on.";
                }
            }
        }

        return null;
    }

    private static InstrumentId NextId(IReadOnlyList<InstrumentEntry> entries)
    {
        var highest = 0;
        foreach (var entry in entries)
        {
            highest = Math.Max(highest, entry.Id.Value);
        }

        return new InstrumentId(highest + 1);
    }

    private async Task SaveAsync(IReadOnlyList<InstrumentEntry> entries, CancellationToken cancellationToken)
    {
        await _store.SaveAsync(entries, cancellationToken).ConfigureAwait(false);
        _entries = entries;
    }

    #endregion

    /// <summary>The entries, read from the store the first time.</summary>
    private async Task<IReadOnlyList<InstrumentEntry>> EntriesAsync(CancellationToken cancellationToken)
    {
        var entries = _entries;
        if (entries is not null)
        {
            return entries;
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await LoadedEntriesAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>The entries, read from the store if not yet; the gate is held.</summary>
    /// <exception cref="InvalidDataException">What the store holds breaks the rules of the reference.</exception>
    private async Task<IReadOnlyList<InstrumentEntry>> LoadedEntriesAsync(CancellationToken cancellationToken)
    {
        if (_entries is not null)
        {
            return _entries;
        }

        var entries = await _store.LoadAsync(cancellationToken).ConfigureAwait(false);
        var error = ReferenceConsistency.FindError(entries);
        if (error is not null)
        {
            throw new InvalidDataException($"The instrument reference is inconsistent: {error}");
        }

        _entries = entries;
        return entries;
    }
}
