using BookTranslator.App.Services;
using BookTranslator.Core.Engine;
using BookTranslator.Core.Jobs;
using BookTranslator.Core.Status;

namespace BookTranslator.App.Hosting;

/// <summary>The state of the job and the engine as the tray tooltip's text.</summary>
public sealed class TrayTooltip : IDisposable
{
    private readonly JobService _jobs;
    private readonly EngineService _engine;
    private readonly TimeProvider _time;
    private readonly string? _version;
    private readonly IDisposable _jobChanges;
    private readonly IDisposable _engineChanges;

    public TrayTooltip(JobService jobs, EngineService engine, TimeProvider time, string? version)
    {
        (_jobs, _engine, _time, _version) = (jobs, engine, time, version);
        _jobChanges = jobs.Changes.Subscribe(OnChange);
        _engineChanges = engine.Changes.Subscribe(OnChange);
    }

    /// <summary>Raised on the thread that made the change.</summary>
    public event Action? Changed;

    public string Current => TrayStatus.Compose(new TrayStatusInput(
        Job(_jobs.Current), Engine(_engine.Status.State), Outcome(_jobs.LastOutcome), _time.GetLocalNow(),
        Queue(_jobs.Queue), _version));

    public void Dispose()
    {
        _jobChanges.Dispose();
        _engineChanges.Dispose();
    }

    private void OnChange() => Changed?.Invoke();

    private TrayJob? Job(JobState? job) => job is null
        ? null
        : new TrayJob(job.Title, Phase(job.Phase),
            job.Progress?.Completed, job.Progress?.Total, job.Progress?.Remaining,
            job.Progress?.Finish is { } finish ? Local(finish) : null);

    private static TrayJobPhase Phase(JobPhase phase) => phase switch
    {
        JobPhase.StartingEngine => TrayJobPhase.StartingEngine,
        JobPhase.Translating => TrayJobPhase.Translating,
        JobPhase.Yielding => TrayJobPhase.Translating,
        JobPhase.Stopping => TrayJobPhase.Stopping,
        _ => throw new ArgumentOutOfRangeException(nameof(phase), phase, "Unknown job phase."),
    };

    private TrayQueue Queue(QueueSnapshot queue) =>
        new(queue.Waiting, queue.Paused, queue.StartAt is { } at ? Local(at) : null);

    private static TrayEngine Engine(EngineState state) => state switch
    {
        EngineState.Failed => TrayEngine.Failed,
        EngineState.Starting or EngineState.Loading or EngineState.Ready => TrayEngine.Running,
        _ => TrayEngine.Off,
    };

    private TrayOutcome? Outcome(JobOutcome? last) => last is null
        ? null
        : new TrayOutcome(last.Title, last.Succeeded, last.Cancelled, Local(last.Finished));

    private DateTimeOffset Local(DateTimeOffset value) => TimeZoneInfo.ConvertTime(value, _time.LocalTimeZone);
}
