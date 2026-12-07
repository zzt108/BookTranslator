using System.Threading.Channels;
using BookTranslator.App.Hosting;
using BookTranslator.Core.Engine;
using BookTranslator.Core.Platform;
using BookTranslator.Core.Projects;
using BookTranslator.Core.Translation;

namespace BookTranslator.App.Services;

public enum JobKind { Full, Trial, Retranslate }

public enum JobPhase { Waiting, StartingEngine, Translating, Cancelling }

public sealed record JobState(string Slug, string Title, JobKind Kind, JobPhase Phase, DateTimeOffset? StartAt,
                              RunProgress? Progress);

public sealed record JobOutcome(string Slug, string Title, JobKind Kind, bool Succeeded, string Message,
                                DateTimeOffset Finished, TimeSpan Duration, RunResult? Result, bool Cancelled = false);

/// <summary>Runs at most one job, away from any browser circuit: a closed tab cancels nothing.</summary>
public sealed class JobService : BackgroundService
{
    private sealed record Job(string Slug, string Title, JobKind Kind, DateTimeOffset? StartAt,
                              string ProfileId, int? Limit, ChunkId? Chunk, bool FromScratch = false);

    private readonly IProjectStore _projects;
    private readonly IProfileStore _profiles;
    private readonly EngineService _engine;
    private readonly TranslationRun _run;
    private readonly ISleepBlocker _sleep;
    private readonly SettingsStore _settings;
    private readonly JobGate _gate;
    private readonly TimeProvider _time;
    private readonly ILogger<JobService> _logger;

    private readonly Lock _lock = new();
    private readonly Channel<(Job Job, CancellationTokenSource Cancel)> _queue =
        Channel.CreateUnbounded<(Job, CancellationTokenSource)>();
    private CancellationTokenSource? _cancel;
    private TaskCompletionSource? _finished;
    private JobState? _current;

    public JobService(IProjectStore projects, IProfileStore profiles, EngineService engine, TranslationRun run,
        ISleepBlocker sleep, SettingsStore settings, JobGate gate, TimeProvider time, ILogger<JobService> logger)
    {
        (_projects, _profiles, _engine, _run, _sleep) = (projects, profiles, engine, run, sleep);
        (_settings, _gate, _time, _logger) = (settings, gate, time, logger);
        Changes = new ChangeNotifier("jobs", logger);
    }

    public ChangeNotifier Changes { get; }

    public JobState? Current
    {
        get { lock (_lock) return _current; }
    }

    public JobOutcome? LastOutcome { get; private set; }

    public bool IsRunning => Current is not null;

    public bool IsBusyWith(string slug) => Current?.Slug == slug;

    /// <summary>Translates the whole book, now or at the given time.</summary>
    public void Start(string slug, DateTimeOffset? at = null)
    {
        var project = Load(slug);
        Enqueue(new Job(slug, project.Title, JobKind.Full, at, project.ProfileId, null, null));
    }

    public void StartTrial(string slug, string profileId, int chunks) =>
        EnqueueTrial(slug, profileId, chunks, fromScratch: false);

    /// <summary>"Re-run": the trial of that profile starts from nothing.</summary>
    public void RerunTrial(string slug, string profileId, int chunks) =>
        EnqueueTrial(slug, profileId, chunks, fromScratch: true);

    private void EnqueueTrial(string slug, string profileId, int chunks, bool fromScratch)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(chunks);
        Enqueue(new Job(slug, Load(slug).Title, JobKind.Trial, null, profileId, chunks, null, fromScratch));
    }

    public void Retranslate(string slug, ChunkId chunk)
    {
        var project = Load(slug);
        EnsureNoDrift(slug); // here, so the Review tab shows the refusal at the button
        Enqueue(new Job(slug, project.Title, JobKind.Retranslate, null, project.ProfileId, null, chunk));
    }

    public void Cancel()
    {
        lock (_lock)
        {
            if (_current is null) return;
            _current = _current with { Phase = JobPhase.Cancelling };
            _cancel?.Cancel();
        }
        Changes.Notify();
    }

    public async Task CancelAndWaitAsync()
    {
        Task? finished;
        lock (_lock) finished = _finished?.Task;
        Cancel();
        if (finished is not null) await Task.WhenAny(finished, Task.Delay(TimeSpan.FromSeconds(15)));
    }

    /// <summary>Settings changed since the project's run started; empty when there is nothing to protect.</summary>
    public IReadOnlyList<string> Drift(string slug)
    {
        var project = Load(slug);
        var paths = _projects.PathsFor(slug);
        var glossary = new RunPlan(project, paths, Profile(project.ProfileId)).ReadGlossary();
        return RunManifest.Drift(paths, RunFingerprint.Create(project, Profile(project.ProfileId), glossary));
    }

    /// <summary>Puts the run's settings back into the project. Returns what could not be restored.</summary>
    public IReadOnlyList<string> RestoreSettings(string slug)
    {
        EnsureIdle(slug);
        var paths = _projects.PathsFor(slug);
        var run = RunManifest.Load(paths) ?? throw new InvalidOperationException("There is no run to restore from.");
        var restored = RunRestore.From(run, Load(slug), _profiles.All());
        _projects.Save(restored.Project);
        BookTranslator.Core.AtomicFile.WriteAllText(paths.Glossary, restored.Glossary);
        return restored.Unrestored;
    }

    public void ResetRun(string slug)
    {
        EnsureIdle(slug);
        RunManifest.Reset(_projects.PathsFor(slug), _time.GetLocalNow());
        Changes.Notify();
    }

    /// <summary>Projects whose full run did not finish: offered for resume.</summary>
    public IReadOnlyList<(TranslationProject Project, RunManifest Run)> UnfinishedRuns() =>
        _projects.List()
            .Where(p => !IsBusyWith(p.Slug))
            .Select(p => (Project: p, Run: RunManifest.Load(_projects.PathsFor(p.Slug))))
            .Where(x => x.Run is { Finished: null })
            .Select(x => (x.Project, x.Run!))
            .ToList();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var (job, cancel) in _queue.Reader.ReadAllAsync(stoppingToken))
        {
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken, cancel.Token);
            var started = _time.GetTimestamp();
            JobOutcome outcome;
            try
            {
                var (message, result) = await RunAsync(job, linked.Token);
                outcome = Outcome(job, true, message, started, result);
            }
            catch (OperationCanceledException) when (linked.IsCancellationRequested)
            {
                outcome = Outcome(job, false, "Cancelled.", started, null) with { Cancelled = true };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "The job of {Project} failed.", job.Slug);
                outcome = Outcome(job, false, ex.Message, started, null);
            }

            _logger.LogInformation("{Kind} job of {Project}: {Message}", job.Kind, job.Slug, outcome.Message);
            TaskCompletionSource? finished;
            lock (_lock)
            {
                LastOutcome = outcome;
                _current = null;
                _cancel = null;
                finished = _finished;
                _finished = null;
            }
            cancel.Dispose();
            finished?.TrySetResult();
            Changes.Notify();
        }
    }

    private async Task<(string Message, RunResult? Result)> RunAsync(Job job, CancellationToken ct)
    {
        // Held while waiting too: a computer that falls asleep before the start time never starts.
        using var awake = _sleep.Block($"Translating {job.Title}");

        if (job.StartAt is { } at)
        {
            // Short naps against the clock: one long delay drifts when the machine was suspended.
            while (_time.GetLocalNow() < at)
            {
                var left = at - _time.GetLocalNow();
                var nap = TimeSpan.FromSeconds(15);
                await Task.Delay(left < nap && left > TimeSpan.Zero ? left : nap, _time, ct);
            }
        }

        var project = Load(job.Slug);
        var plan = new RunPlan(project, _projects.PathsFor(job.Slug), Profile(job.ProfileId), job.Limit,
            job.FromScratch);
        if (job.Kind is JobKind.Full or JobKind.Retranslate) EnsureNoDrift(job.Slug);

        using var inside = _gate.Enter();
        bool needsModel = job.Kind == JobKind.Retranslate || TranslationRun.NeedsModel(plan);
        bool usesEngine = needsModel && !_settings.Current.FakeModel;

        for (int attempt = 1; ; attempt++)
        {
            bool wasReady = false; // only a failure mid-run is worth a restart, not a start that never worked
            try
            {
                if (usesEngine)
                {
                    await EnsureEngineAsync(plan.Profile, ct);
                    wasReady = true;
                }
                Update(s => s with { Phase = JobPhase.Translating });

                if (job.Chunk is { } chunk)
                {
                    await _run.RetranslateAsync(plan, chunk, ct);
                    return ($"Chunk {chunk} translated again.", null);
                }
                var result = await _run.ExecuteAsync(plan, new Report(p => Update(s => s with { Progress = p })), ct);
                if (result.TitleNote is { } titleNote)
                    _logger.LogWarning("{Project}: {Note}", job.Slug, titleNote);
                if (result.Output is { NotDeleted.Count: > 0 } output)
                    _logger.LogWarning("{Project}: old output files could not be deleted and stay for the next rebuild: {Files}",
                        job.Slug, string.Join(", ", output.NotDeleted));
                if (result.Output?.PathNote is { } pathNote)
                    _logger.LogWarning("{Project}: {Note}", job.Slug, pathNote);
                return ($"Done: {result.Summary}.", result);
            }
            catch (Exception ex) when (wasReady && attempt == 1 && !ct.IsCancellationRequested
                                       && _engine.Status.State == EngineState.Failed)
            {
                // The run resumes from its chunk files after the restart, a re-run from scratch included.
                plan = plan with { FromScratch = false };
                _logger.LogWarning(ex, "The engine failed during the job; restarting it once.");
            }
        }
    }

    private async Task EnsureEngineAsync(ModelProfile profile, CancellationToken ct)
    {
        // Always asked: only the host knows whether the ready server still matches the profile (it may have been
        // edited since), and it returns at once when it does.
        if (!_engine.IsReadyWith(profile)) Update(s => s with { Phase = JobPhase.StartingEngine });
        await _engine.StartAsync(profile, ct);
        if (_engine.IsReadyWith(profile)) return;
        var failure = _engine.Status.Failure;
        throw new InvalidOperationException($"The engine did not start. {failure?.Message} {failure?.Suggestion}".Trim());
    }

    private void Enqueue(Job job)
    {
        Profile(job.ProfileId);
        var cancel = new CancellationTokenSource();
        lock (_lock)
        {
            if (_current is not null)
            {
                cancel.Dispose();
                throw new InvalidOperationException("A job is already running.");
            }
            _cancel = cancel;
            _finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _current = new JobState(job.Slug, job.Title, job.Kind,
                job.StartAt is null ? JobPhase.StartingEngine : JobPhase.Waiting, job.StartAt, null);
        }
        _queue.Writer.TryWrite((job, cancel));
        Changes.Notify();
    }

    private void Update(Func<JobState, JobState> change)
    {
        lock (_lock)
        {
            if (_current is null || _current.Phase == JobPhase.Cancelling) return;
            _current = change(_current);
        }
        Changes.Notify();
    }

    private JobOutcome Outcome(Job job, bool succeeded, string message, long started, RunResult? result) =>
        new(job.Slug, job.Title, job.Kind, succeeded, message, _time.GetLocalNow(), _time.GetElapsedTime(started), result);

    private TranslationProject Load(string slug) =>
        _projects.Load(slug) ?? throw new InvalidOperationException($"There is no project {slug}.");

    private ModelProfile Profile(string id) =>
        _profiles.Get(id) ?? throw new InvalidOperationException($"There is no profile {id}.");

    private void EnsureNoDrift(string slug)
    {
        if (Drift(slug) is { Count: > 0 } changed) throw new SettingsDriftException(changed);
    }

    private void EnsureIdle(string slug)
    {
        if (IsBusyWith(slug)) throw new InvalidOperationException("A job is running for this project.");
    }

    /// <summary>Unlike <see cref="Progress{T}"/> it reports in order and on the job's thread.</summary>
    private sealed class Report(Action<RunProgress> report) : IProgress<RunProgress>
    {
        void IProgress<RunProgress>.Report(RunProgress value) => report(value);
    }
}
