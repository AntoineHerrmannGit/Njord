using Microsoft.CodeAnalysis;

namespace Njord.Serialization.Generators;

/// <summary>What the generator found for one <c>[BusMessage]</c> type: its source, its catalog entry, its errors.</summary>
internal sealed class MessageModel
{
    public MessageModel(int typeId, string fullName, string description, string? source, IReadOnlyList<Diagnostic> errors, Location location)
    {
        TypeId = typeId;
        FullName = fullName;
        Description = description;
        Source = source;
        Errors = errors;
        Location = location;
    }

    /// <summary>Identifier of the message type on the wire.</summary>
    public int TypeId { get; }

    /// <summary>Full name of the message type, e.g. <c>Njord.Contracts.MarketData.QuoteUpdate</c>.</summary>
    public string FullName { get; }

    /// <summary>Canonical description of the layout, hashed into the contract fingerprint.</summary>
    public string Description { get; }

    /// <summary>Generated serializer, or null when the message has errors.</summary>
    public string? Source { get; }

    public IReadOnlyList<Diagnostic> Errors { get; }

    /// <summary>Where the message is declared, for errors about it.</summary>
    public Location Location { get; }
}
