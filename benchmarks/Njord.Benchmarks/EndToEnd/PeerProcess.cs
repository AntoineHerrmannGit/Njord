using System.Diagnostics;
using System.Reflection;
using System.Text;

namespace Njord.Benchmarks.EndToEnd;

/// <summary>
/// A peer of the end-to-end measure: this same executable, started again with the <c>peer</c> command, whose
/// standard output is read line by line.
/// </summary>
internal sealed class PeerProcess : IAsyncDisposable
{
    private readonly Process _process;
    private readonly StringBuilder _errors = new();

    private PeerProcess(Process process)
    {
        _process = process;
    }

    public string Errors
    {
        get
        {
            lock (_errors)
            {
                return _errors.ToString();
            }
        }
    }

    public static PeerProcess Start(IEnumerable<string> arguments)
    {
        var start = new ProcessStartInfo
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };

        // The peers stand for the other processes of the desk, which keep the workstation GC; only the router runs
        // as the Host does.
        start.Environment["DOTNET_gcServer"] = "0";
        var executable = Environment.ProcessPath ?? throw new InvalidOperationException("The path of the running executable is unknown.");
        start.FileName = executable;
        var isRunByTheDotnetHost = Path.GetFileNameWithoutExtension(executable) == "dotnet";
        if (isRunByTheDotnetHost)
        {
            start.ArgumentList.Add(Assembly.GetExecutingAssembly().Location);
        }

        start.ArgumentList.Add(PeerCommand.Name);
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        var process = Process.Start(start) ?? throw new InvalidOperationException("The peer process did not start.");
        var peer = new PeerProcess(process);
        process.ErrorDataReceived += (_, line) => peer.KeepError(line.Data);
        process.BeginErrorReadLine();
        return peer;
    }

    /// <summary>The next line of the peer; null if it ended, or said nothing within <paramref name="patience"/>.</summary>
    public async Task<string?> ReadLineAsync(TimeSpan patience)
    {
        try
        {
            return await _process.StandardOutput.ReadLineAsync().WaitAsync(patience);
        }
        catch (TimeoutException)
        {
            return null;
        }
    }

    public async ValueTask DisposeAsync()
    {
        using var patience = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        try
        {
            await _process.WaitForExitAsync(patience.Token);
        }
        catch (OperationCanceledException)
        {
            _process.Kill(entireProcessTree: true);
        }

        _process.Dispose();
    }

    private void KeepError(string? line)
    {
        if (line is null)
        {
            return;
        }

        lock (_errors)
        {
            _errors.AppendLine(line);
        }
    }
}
