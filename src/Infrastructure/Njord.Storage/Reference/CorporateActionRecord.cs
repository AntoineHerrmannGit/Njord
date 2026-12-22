namespace Njord.Storage.Reference;

/// <summary>
/// A corporate action as written in JSON. The kind says which fields it uses: a split 4:1 has <c>received</c> 4 and
/// <c>held</c> 1.
/// </summary>
internal sealed class CorporateActionRecord
{
    /// <summary><c>split</c>, <c>stockDividend</c>, <c>cashDividend</c>, <c>spinOff</c> or <c>rightsIssue</c>.</summary>
    public string? Kind { get; set; }

    /// <summary>The ex-date, as <c>yyyy-MM-dd</c>.</summary>
    public DateOnly ExDate { get; set; }

    /// <summary>Shares received; new shares for a rights issue.</summary>
    public int? Received { get; set; }

    /// <summary>For this number of shares held; rights for a rights issue.</summary>
    public int? Held { get; set; }

    /// <summary>The gross amount per share of a cash dividend.</summary>
    public decimal? Amount { get; set; }

    /// <summary>The currency of a cash dividend.</summary>
    public string? Currency { get; set; }

    /// <summary>The payment date of a cash dividend, as <c>yyyy-MM-dd</c>.</summary>
    public DateOnly? PaymentDate { get; set; }

    /// <summary>The identity of the instrument received: the new company of a spin-off, or the rights.</summary>
    public int? ReceivedInstrument { get; set; }

    /// <summary>The subscription price of a rights issue.</summary>
    public decimal? SubscriptionPrice { get; set; }

    /// <summary>Who told it: <c>MASSIVE</c>, or <c>MANUAL</c> when entered by hand (the default).</summary>
    public string? Origin { get; set; }

    /// <summary>When Njord recorded it, in UTC; may be left out by hand, and it then counts as always known.</summary>
    public DateTime? RecordedAt { get; set; }

    /// <summary>When Njord learnt that it was cancelled, in UTC; null while it stands.</summary>
    public DateTime? WithdrawnAt { get; set; }
}
