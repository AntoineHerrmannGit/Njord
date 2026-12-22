namespace Njord.Host;

/// <summary>
/// The jobs a service of the Host runs in the background for the commands it acknowledged, each under the identifier its
/// sender chose. Stopping them cancels those still running and waits for them.
/// </summary>
internal sealed class BackgroundJobs : IDisposable
{
    private readonly CancellationTokenSource _stopping = new();
    private readonly Dictionary<Guid, Task> _running = [];
    private readonly Lock _gate = new();

    /// <summary>
    /// Starts <paramref name="job"/> as <paramref name="id"/>; returns null, or why it was not started. The job handles its
    /// own failures; its token is cancelled when the Host stops.
    /// </summary>
    public string? TryStart(Guid id, Func<CancellationToken, Task> job)
    {
        lock (_gate)
        {
            if (_stopping.IsCancellationRequested)
            {
                return "The Host is stopping.";
            }

            if (_running.ContainsKey(id))
            {
                return $"{id:N} is already running.";
            }

            // The job ends by leaving the dictionary, which waits for this lock: it is always added before it leaves.
            _running.Add(id, Task.Run(() => RunAsync(id, job), CancellationToken.None));
            return null;
        }
    }

    /// <summary>Refuses new jobs, cancels those running and waits for them, until <paramref name="cancellationToken"/> gives up.</summary>
    public async Task StopAsync(CancellationToken cancellationToken)
    {
        List<Task> running;
        lock (_gate)
        {
            _stopping.Cancel();
            running = [.. _running.Values];
        }

        await Task.WhenAll(running).WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    public void Dispose()
        => _stopping.Dispose();

    private async Task RunAsync(Guid id, Func<CancellationToken, Task> job)
    {
        try
        {
            await job(_stopping.Token).ConfigureAwait(false);
        }
        finally
        {
            lock (_gate)
            {
                _running.Remove(id);
            }
        }
    }
}
