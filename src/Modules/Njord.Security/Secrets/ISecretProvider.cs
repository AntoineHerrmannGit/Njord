namespace Njord.Security.Secrets;

/// <summary>
/// Gives the secrets Njord needs, such as the API key of a data vendor, from outside the repository (NF-08): a
/// configuration file first, environment variables or a vault later, each a new implementation.
/// </summary>
public interface ISecretProvider
{
    /// <summary>The secret named <paramref name="name"/>, or null when none is configured.</summary>
    Task<string?> FindSecretAsync(string name, CancellationToken cancellationToken);
}
