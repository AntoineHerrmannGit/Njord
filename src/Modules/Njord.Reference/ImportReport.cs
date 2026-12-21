namespace Njord.Reference;

/// <summary>What an import did: each instrument with its outcome, the warnings of the provider, or why nothing was done.</summary>
public sealed record ImportReport
{
    private ImportReport(IReadOnlyList<ImportedInstrument> instruments, IReadOnlyList<string> warnings, string? failure)
    {
        Instruments = instruments;
        Warnings = warnings;
        Failure = failure;
    }

    /// <summary>Each instrument described, with what was done.</summary>
    public IReadOnlyList<ImportedInstrument> Instruments { get; }

    /// <summary>What the provider could not tell, for the user.</summary>
    public IReadOnlyList<string> Warnings { get; }

    /// <summary>Why nothing was imported, for the user; null when the provider answered.</summary>
    public string? Failure { get; }

    /// <summary>True when the provider answered and no instrument was refused.</summary>
    public bool IsComplete
        => Failure is null && Instruments.All(instrument => instrument.Outcome != ImportOutcome.Refused);

    /// <summary>The import of <paramref name="instruments"/>.</summary>
    public static ImportReport Done(IReadOnlyList<ImportedInstrument> instruments, IReadOnlyList<string> warnings)
        => new(instruments, warnings, null);

    /// <summary>Nothing was imported, for <paramref name="reason"/>.</summary>
    public static ImportReport Failed(string reason)
        => new([], [], reason);
}
