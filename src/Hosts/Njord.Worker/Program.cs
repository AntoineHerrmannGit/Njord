using System.Text;

namespace Njord.Worker;

/// <summary>Entry point of the Worker process: runs the backtest given by the Host on the standard input, then ends.</summary>
internal static class Program
{
    public static async Task<int> Main()
    {
        var encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        using var input = new StreamReader(Console.OpenStandardInput(), encoding);
        await using var output = new StreamWriter(Console.OpenStandardOutput(), encoding);
        return await BacktestWorker.RunAsync(input, output, Console.Error).ConfigureAwait(false);
    }
}
