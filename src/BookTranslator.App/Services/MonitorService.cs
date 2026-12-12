using BookTranslator.Core;
using BookTranslator.Core.Jobs;
using BookTranslator.Core.Monitoring;
using Microsoft.AspNetCore.Components.Server.Circuits;

namespace BookTranslator.App.Services;

/// <summary>How many browser tabs are connected.</summary>
public sealed class CircuitCounter : CircuitHandler
{
    private int _count;

    public int Count => Volatile.Read(ref _count);

    public override Task OnConnectionUpAsync(Circuit circuit, CancellationToken ct)
    {
        Interlocked.Increment(ref _count);
        return Task.CompletedTask;
    }

    public override Task OnConnectionDownAsync(Circuit circuit, CancellationToken ct)
    {
        Interlocked.Decrement(ref _count);
        return Task.CompletedTask;
    }
}

/// <summary>Reads GPU and RAM every two seconds, but only while somebody looks or a job runs.</summary>
public sealed class MonitorService(
    IResourceProbe probe, CircuitCounter circuits, JobService jobs, ILogger<MonitorService> logger)
    : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(2);

    public ChangeNotifier Changes { get; } = new("monitor", logger);

    public ResourceSnapshot? Snapshot { get; private set; }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            if (circuits.Count == 0 && !jobs.IsRunning) continue;
            try
            {
                Snapshot = await probe.ProbeAsync(stoppingToken);
                Changes.Notify();
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Reading the resources failed.");
            }
        }
    }
}
