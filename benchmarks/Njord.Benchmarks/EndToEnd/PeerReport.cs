using System.Globalization;

namespace Njord.Benchmarks.EndToEnd;

/// <summary>The line of <c>key=value</c> pairs a peer reports at the end of its run.</summary>
internal sealed class PeerReport
{
    private readonly Dictionary<string, string> _values;

    private PeerReport(Dictionary<string, string> values)
    {
        _values = values;
    }

    public bool IsComplete
        => Text("outcome") == "complete";

    public static PeerReport Parse(string line)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var pair in line.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var separator = pair.IndexOf('=', StringComparison.Ordinal);
            if (separator > 0)
            {
                values[pair[..separator]] = pair[(separator + 1)..];
            }
        }

        return new PeerReport(values);
    }

    public string Text(string key)
    {
        if (_values.TryGetValue(key, out var value))
        {
            return value;
        }

        return "?";
    }

    public double Number(string key)
    {
        if (_values.TryGetValue(key, out var value) && double.TryParse(value, CultureInfo.InvariantCulture, out var number))
        {
            return number;
        }

        return double.NaN;
    }
}
