namespace Njord.Storage.Reference;

/// <summary>A dated identifier of a reference file, as written in JSON, such as <c>NJORD</c> <c>EQ:META.US</c> from <c>2022-06-09</c>.</summary>
internal sealed class IdentifierRecord
{
    /// <summary>The scheme, such as <c>NJORD</c>, <c>MASSIVE</c> or <c>ISIN</c>.</summary>
    public string? Scheme { get; set; }

    /// <summary>The value in the scheme, such as <c>I:SPX</c>.</summary>
    public string? Value { get; set; }

    /// <summary>The MIC of the venue, for venue-scoped schemes such as <c>TICKER</c>; null otherwise.</summary>
    public string? Venue { get; set; }

    /// <summary>The first day it applies, as <c>yyyy-MM-dd</c>.</summary>
    public string? From { get; set; }

    /// <summary>The first day it no longer applies, as <c>yyyy-MM-dd</c>; null while it still applies.</summary>
    public string? Until { get; set; }
}
