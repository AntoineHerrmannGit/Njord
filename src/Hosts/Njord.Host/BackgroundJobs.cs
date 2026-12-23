namespace Njord.Host;

/// <summary>
/// The jobs a service of the Host runs in the background for the commands it acknowledged, each under the identifier its
/// sender chose. Stopping them cancels those still running and waits for them.
/// </summary>
internal sealed class BackgroundJobs : IDisposable
{
    private readonly CancellationTokenSource _stopping = new();
    private readonly Dictionary<Guid, BackgroundJob> _running = [];
    private readonly Lock _gate = new();

    /// <summary>Number of jobs running.</summary>
    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _running.Count;
            }
        }
    }

    /// <summary>
    /// Starts <paramref name="job"/> as <paramref name="id"/>; returns null, or why it was not started. The job handles its
    /// own failures; its token is cancelled when the Host stops, or by
    /// <see cref="TryCancel"/>.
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
            var stopping = CancellationTokenSource.CreateLinkedTokenSource(_stopping.Token);
            var task = Task.Run(() => RunAsync(id, job, stopping), CancellationToken.None);
            _running.Add(id, new BackgroundJob(task, stopping));
            return null;
        }
    }

    /// <summary>Cancels the job <paramref name="id"/> without waiting for its end; false when it is not running.</summary>
    public bool TryCancel(Guid id)
    {
        lock (_gate)
        {
            if (!_running.TryGetValue(id, out var job))
            {
                return false;
            }

            job.Stopping.Cancel();
            return true;
        }
    }

    /// <summary>Refuses new jobs, cancels those running and waits for them, until <paramref name="cancellationToken"/> gives up.</summary>
    public async Task StopAsync(CancellationToken cancellationToken)
    {
        List<Task> running;
        lock (_gate)
        {
            _stopping.Cancel();
            running = _running.Values.Select(job => job.Task).ToList();
        }

        await Task.WhenAll(running).WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    public void Dispose()
        => _stopping.Dispose();

    private async Task RunAsync(Guid id, Func<CancellationToken, Task> job, CancellationTokenSource stopping)
    {
        try
        {
            await job(stopping.Token).ConfigureAwait(false);
        }
        finally
        {
            lock (_gate)
            {
                _running.Remove(id);
                stopping.Dispose();
            }
        }
    }
}
