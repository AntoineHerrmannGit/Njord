namespace Njord.Host.Tests;

public sealed class BackgroundJobsTests : IDisposable
{
    private static readonly TimeSpan _patience = TimeSpan.FromSeconds(10);

    private readonly BackgroundJobs _jobs = new();

    public void Dispose()
        => _jobs.Dispose();

    [Fact]
    public async Task Identifier_of_a_running_job_is_refused_until_it_ends()
    {
        var id = Guid.NewGuid();
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        Assert.Null(_jobs.TryStart(id, _ => release.Task));
        Assert.Contains("already running", _jobs.TryStart(id, _ => Task.CompletedTask), StringComparison.Ordinal);
        Assert.Null(_jobs.TryStart(Guid.NewGuid(), _ => Task.CompletedTask));

        release.SetResult();
        await _jobs.StopAsync(TestContext.Current.CancellationToken).WaitAsync(_patience, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Cancelling_a_job_leaves_the_others_running()
    {
        var id = Guid.NewGuid();
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cancelled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var isOtherCancelled = false;
        _jobs.TryStart(id, async stopping =>
        {
            await Task.Delay(Timeout.Infinite, stopping).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            cancelled.SetResult();
        });
        _jobs.TryStart(Guid.NewGuid(), async stopping =>
        {
            await release.Task;
            isOtherCancelled = stopping.IsCancellationRequested;
        });

        Assert.True(_jobs.TryCancel(id));
        Assert.False(_jobs.TryCancel(Guid.NewGuid()));
        await cancelled.Task.WaitAsync(_patience, TestContext.Current.CancellationToken);
        release.SetResult();
        while (_jobs.Count > 0)
        {
            await Task.Delay(1, TestContext.Current.CancellationToken);
        }

        Assert.False(isOtherCancelled);
    }

    [Fact]
    public async Task Stopping_cancels_the_running_jobs_waits_for_them_and_refuses_new_ones()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var wasCancelled = false;
        _jobs.TryStart(Guid.NewGuid(), async stopping =>
        {
            started.SetResult();
            try
            {
                await Task.Delay(Timeout.Infinite, stopping);
            }
            catch (OperationCanceledException)
            {
                wasCancelled = true;
            }
        });
        await started.Task.WaitAsync(_patience, TestContext.Current.CancellationToken);

        await _jobs.StopAsync(TestContext.Current.CancellationToken).WaitAsync(_patience, TestContext.Current.CancellationToken);

        Assert.True(wasCancelled);
        Assert.Contains("stopping", _jobs.TryStart(Guid.NewGuid(), _ => Task.CompletedTask), StringComparison.Ordinal);
    }
}
