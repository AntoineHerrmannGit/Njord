namespace Njord.Host;

/// <summary>A job of <see cref="BackgroundJobs"/>.</summary>
/// <param name="Task">Its execution.</param>
/// <param name="Stopping">Cancels it.</param>
internal sealed record BackgroundJob(Task Task, CancellationTokenSource Stopping);
