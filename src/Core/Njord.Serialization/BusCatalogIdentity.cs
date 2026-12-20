namespace Njord.Serialization;

/// <summary>
/// Which contracts a process speaks on the bus: one generated catalog, by the name of its assembly and the fingerprint
/// of its message layouts. Two processes talk only when they declare exactly the same catalogs.
/// </summary>
/// <param name="Name">Name of the assembly that declares the messages, e.g. <c>Njord.Contracts</c>.</param>
/// <param name="Fingerprint">Fingerprint of the message layouts of that assembly.</param>
public sealed record BusCatalogIdentity(string Name, ulong Fingerprint)
{
    /// <summary>The name and the fingerprint in hexadecimal, e.g. <c>Njord.Contracts#8A5308562561F1D0</c>.</summary>
    public override string ToString()
        => $"{Name}#{Fingerprint:X16}";
}
