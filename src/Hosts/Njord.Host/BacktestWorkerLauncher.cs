using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Njord.Contracts.Backtests;

namespace Njord.Host;

/// <summary>
/// Runs each backtest in a Worker, a process of its own: a strategy that crashes, or takes all the memory, harms nothing
/// else. The Worker receives its job on its standard input and answers on its standard output (<see cref="BacktestJob"/>).
/// </summary>
internal sealed class BacktestWorkerLauncher
{
    /// <summary>Time left to a Worker to end by itself once asked to; it is killed afterwards.</summary>
    private static readonly TimeSpan _grace = TimeSpan.FromSeconds(5);

    private static readonly UTF8Encoding _encoding = new(encoderShouldEmitUTF8Identifier: false);

    private readonly string _workerPath;
    private readonly IReadOnlyDictionary<string, string?> _configuration;

    /// <summary>Creates the launcher of the Worker at <paramref name="workerPath"/>, which receives <paramref name="configuration"/>.</summary>
    public BacktestWorkerLauncher(string workerPath, IReadOnlyDictionary<string, string?> configuration)
    {
        _workerPath = workerPath;
        _configuration = configuration;
    }

    /// <summary>Runs a backtest to its end; always tells how it ended, even when its process could not start or crashed.</summary>
    /// <param name="id">The backtest.</param>
    /// <param name="request">What to run, see <see cref="RunBacktest.Request"/>.</param>
    /// <param name="onProgress">Told how far it is.</param>
    /// <param name="stopping">Stops the backtest.</param>
    public async Task<BacktestFinished> RunAsync(Guid id, string request, Func<BacktestProgressed, Task> onProgress, CancellationToken stopping)
    {
        ArgumentNullException.ThrowIfNull(onProgress);
        using var process = new Process { StartInfo = StartInfoOf(_workerPath) };
        try
        {
            process.Start();
        }
        catch (Win32Exception exception)
        {
            return Failed(id, $"The Worker '{_workerPath}' cannot be started: {exception.Message}");
        }

        var errors = process.StandardError.ReadToEndAsync(CancellationToken.None);
        await SendAsync(process, new BacktestJob(id, request, _configuration)).ConfigureAwait(false);

        using var killing = new CancellationTokenSource();
        await using var kill = killing.Token.Register(() => process.Kill(entireProcessTree: true)).ConfigureAwait(false);
        BacktestFinished? finished;
        await using (stopping.Register(() => AskToStop(process, killing)).ConfigureAwait(false))
        {
            finished = await ReadAsync(process, onProgress).ConfigureAwait(false);
        }

        await process.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
        if (finished is not null)
        {
            return finished;
        }

        if (stopping.IsCancellationRequested)
        {
            return new BacktestFinished(id, BacktestOutcome.Stopped, ["The backtest was stopped."], [], null);
        }

        var error = (await errors.ConfigureAwait(false)).Trim();
        return Failed(id, $"The Worker ended with the code {process.ExitCode} before the end of the backtest. {error}".TrimEnd());
    }

    private static BacktestFinished Failed(Guid id, string reason)
        => new(id, BacktestOutcome.Failed, [reason], [], null);

    #region Process

    private static ProcessStartInfo StartInfoOf(string workerPath)
        => new(workerPath)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = _encoding,
            StandardOutputEncoding = _encoding,
            StandardErrorEncoding = _encoding,
        };

    private static void AskToStop(Process process, CancellationTokenSource killing)
    {
        killing.CancelAfter(_grace);
        try
        {
            process.StandardInput.Close();
        }
        catch (IOException)
        {
            // The Worker is already gone.
        }
    }

    #endregion

    #region Messages

    private static async Task SendAsync(Process process, BacktestJob job)
    {
        try
        {
            await process.StandardInput.WriteLineAsync(JsonSerializer.Serialize(job)).ConfigureAwait(false);
            await process.StandardInput.FlushAsync(CancellationToken.None).ConfigureAwait(false);
        }
        catch (IOException)
        {
            // The Worker ended before reading its job: its missing answer tells it.
        }
    }

    /// <summary>Passes the progress on until the output ends; returns how the backtest ended, null when it was not told.</summary>
    private static async Task<BacktestFinished?> ReadAsync(Process process, Func<BacktestProgressed, Task> onProgress)
    {
        BacktestFinished? finished = null;
        while (true)
        {
            var line = await process.StandardOutput.ReadLineAsync(CancellationToken.None).ConfigureAwait(false);
            if (line is null)
            {
                return finished;
            }

            var output = TryRead(line);
            if (output?.Progressed is not null)
            {
                await onProgress(output.Progressed).ConfigureAwait(false);
            }

            finished ??= output?.Finished;
        }
    }

    /// <summary>Reads a line; null for anything else than a message, such as what a strategy writes on the console.</summary>
    private static BacktestWorkerOutput? TryRead(string line)
    {
        try
        {
            return JsonSerializer.Deserialize<BacktestWorkerOutput>(line);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    #endregion
}
