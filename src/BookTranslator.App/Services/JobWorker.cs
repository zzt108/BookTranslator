using BookTranslator.Core.Jobs;

namespace BookTranslator.App.Services;

/// <summary>Hosts the job loop of <see cref="JobService"/>; all the logic lives in Core.</summary>
public sealed class JobWorker(JobService jobs) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken) => jobs.RunAsync(stoppingToken);
}
