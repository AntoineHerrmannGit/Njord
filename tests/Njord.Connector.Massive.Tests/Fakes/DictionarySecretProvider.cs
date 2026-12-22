using Njord.Security.Secrets;

namespace Njord.Connector.Massive.Tests.Fakes;

/// <summary>Secrets held in memory.</summary>
internal sealed class DictionarySecretProvider : ISecretProvider
{
    private readonly Dictionary<string, string> _secrets = new(StringComparer.Ordinal);

    public void Set(string name, string secret)
        => _secrets[name] = secret;

    public void Remove(string name)
        => _secrets.Remove(name);

    public Task<string?> FindSecretAsync(string name, CancellationToken cancellationToken)
        => Task.FromResult(_secrets.GetValueOrDefault(name));
}
