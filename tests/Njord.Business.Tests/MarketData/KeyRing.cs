using Njord.Security.Secrets;

namespace Njord.Business.Tests.MarketData;

/// <summary>The secrets the desk has configured.</summary>
internal sealed class KeyRing : ISecretProvider
{
    private readonly Dictionary<string, string> _secrets = new(StringComparer.Ordinal);

    public void Add(string name, string secret)
        => _secrets[name] = secret;

    public Task<string?> FindSecretAsync(string name, CancellationToken cancellationToken)
        => Task.FromResult(_secrets.GetValueOrDefault(name));
}
