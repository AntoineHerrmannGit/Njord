using System.Security.Cryptography;
using System.Text;

namespace Njord.Strategies.Library;

/// <summary>Computes a <see cref="StrategyVersion"/> from files, whatever the order they are added in.</summary>
internal sealed class StrategyFingerprint
{
    private readonly SortedDictionary<string, string> _files = new(StringComparer.Ordinal);

    /// <summary>
    /// Adds a text. The end of its lines does not count: Git changes it from one system to another, and the code means the same.
    /// </summary>
    public void AddText(string path, string text)
        => _files.Add(path, Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text.ReplaceLineEndings("\n")))));

    /// <summary>Adds a file of data, every byte of which counts.</summary>
    public void AddData(string path, Stream content)
        => _files.Add(path, Convert.ToHexStringLower(SHA256.HashData(content)));

    public StrategyVersion ToVersion()
    {
        var list = string.Concat(_files.Select(file => $"{file.Value} {file.Key}\n"));
        return new StrategyVersion(Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(list))));
    }
}
