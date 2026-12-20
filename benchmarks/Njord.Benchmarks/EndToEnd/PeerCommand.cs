using System.Globalization;

namespace Njord.Benchmarks.EndToEnd;

/// <summary>
/// A process of the end-to-end measure, started by <see cref="EndToEndCommand"/>:
/// <c>peer subscribe &lt;socket&gt; &lt;warm-up&gt; &lt;events&gt;</c> or
/// <c>peer publish &lt;socket&gt; &lt;events&gt; &lt;events per second, 0 for no limit&gt; &lt;instruments&gt;</c>.
/// It reports on its standard output, one line of <c>key=value</c> pairs.
/// </summary>
internal static class PeerCommand
{
    public const string Name = "peer";
    public const string Subscribe = "subscribe";
    public const string Publish = "publish";

    public static Task<int> RunAsync(string[] args)
    {
        if (args.Length == 4 && args[0] == Subscribe)
        {
            return SubscriberPeer.RunAsync(args[1], Number(args[2]), Number(args[3]));
        }

        if (args.Length == 5 && args[0] == Publish)
        {
            return PublisherPeer.RunAsync(args[1], Number(args[2]), Number(args[3]), Number(args[4]));
        }

        Console.Error.WriteLine("Usage: peer subscribe <socket> <warm-up> <events> | peer publish <socket> <events> <rate> <instruments>");
        return Task.FromResult(2);
    }

    private static int Number(string text)
        => int.Parse(text, CultureInfo.InvariantCulture);
}
