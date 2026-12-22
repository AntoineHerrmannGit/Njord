using Njord.Domain.CorporateActions;

namespace Njord.Reference.CorporateActions;

/// <summary>The corporate actions a provider lists, with warnings on those it could not tell; or why it could not answer.</summary>
public sealed record CorporateActionLookup
{
    private CorporateActionLookup(IReadOnlyList<CorporateAction> actions, IReadOnlyList<string> warnings, ReferenceFailure? failure)
    {
        Actions = actions;
        Warnings = warnings;
        Failure = failure;
    }

    /// <summary>The actions; empty on failure.</summary>
    public IReadOnlyList<CorporateAction> Actions { get; }

    /// <summary>The actions left out, for the user.</summary>
    public IReadOnlyList<string> Warnings { get; }

    /// <summary>Why the provider could not answer; null when it did.</summary>
    public ReferenceFailure? Failure { get; }

    /// <summary>The provider lists <paramref name="actions"/>.</summary>
    public static CorporateActionLookup Found(IReadOnlyList<CorporateAction> actions, IReadOnlyList<string> warnings)
        => new(actions, warnings, null);

    /// <summary>The provider could not answer.</summary>
    public static CorporateActionLookup Failed(ReferenceFailure failure)
        => new([], [], failure);
}
