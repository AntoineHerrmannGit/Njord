using System.Globalization;

namespace Njord.Contracts.Reference;

/// <summary>
/// The topics of the instrument reference (docs/04-protocole-bus.md §12), all handled by the Host. The end of an import
/// is published to <c>reference.import.&lt;id&gt;.finished</c>, that of an update of corporate actions to
/// <c>reference.actions.&lt;id&gt;.updated</c>.
/// </summary>
public static class ReferenceTopics
{
    /// <summary>The topic of <see cref="ResolveInstrument"/>.</summary>
    public const string Resolve = "reference.resolve";

    /// <summary>The topic of <see cref="SearchInstruments"/>.</summary>
    public const string Search = "reference.search";

    /// <summary>The topic of <see cref="ImportInstruments"/>.</summary>
    public const string Import = "reference.import";

    /// <summary>The pattern of the end of every import, e.g. for a screen that shows the reference.</summary>
    public const string EveryImportFinished = "reference.import.*.finished";

    /// <summary>The topic of <see cref="Reference.UpdateCorporateActions"/>.</summary>
    public const string UpdateCorporateActions = "reference.actions";

    /// <summary>The pattern of the end of every update of corporate actions, those of the loads of history included.</summary>
    public const string EveryCorporateActionsUpdated = "reference.actions.*.updated";

    /// <summary>The topic of the <see cref="Reference.CorporateActionsUpdated"/> of an update, or of a load of history.</summary>
    public static string CorporateActionsUpdated(Guid updateId)
        => string.Create(CultureInfo.InvariantCulture, $"{UpdateCorporateActions}.{updateId:N}.updated");

    /// <summary>The topic of the <see cref="InstrumentImportFinished"/> of an import.</summary>
    public static string ImportFinished(Guid importId)
        => string.Create(CultureInfo.InvariantCulture, $"{Import}.{importId:N}.finished");
}
