namespace Njord.Security.Secrets;

/// <summary>The default: no secret is configured, so every connector that needs one says so.</summary>
public sealed class NoSecretProvider : ISecretProvider
{
    /// <inheritdoc />
    public Task<string?> FindSecretAsync(string name, CancellationToken cancellationToken)
        => Task.FromResult<string?>(null);
}
