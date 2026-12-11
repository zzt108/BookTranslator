using System.Threading.Channels;
using BookTranslator.App.Hosting;
using BookTranslator.Core.Engine;
using BookTranslator.Core.Platform;
using BookTranslator.Core.Projects;
using BookTranslator.Core.Translation;

namespace BookTranslator.App.Services;

public enum JobKind { Full, Trial, Retranslate, Repair }

public enum JobPhase { StartingEngine, Translating, Yielding, Stopping }

public sealed record JobState(string Slug, string Title, JobKind Kind, JobPhase Phase, RunProgress? Progress);

public sealed record QueueSnapshot(IReadOnlyList<QueueEntry> Entries, bool Paused, DateTimeOffset? StartAt)
{
    public int Waiting => Entries.Count(e => e.State == QueueEntryState.Waiting);
}

public sealed record JobOutcome(string Slug, string Title, JobKind Kind, bool Succeeded, string Message,
                                DateTimeOffset Finished, TimeSpan Duration, RunResult? Result, bool Cancelled = false);

/// <summary>
/// Runs one job at a time, away from any browser circuit: a closed tab stops nothing. Full runs come from the
/// queue; a trial, a retranslation or a repair is not queued: the running full run steps aside for it.
/// </summary>
public sealed class JobService : BackgroundService
{
    private sealed record Job(string Slug, string Title, JobKind Kind, string? ProfileId = null, int? Limit = null,
                              ChunkId? Chunk = null, bool FromScratch = false);

    /// <summary>Why the user ended the running job.</summary>
    private enum StopReason { None, Pause, Stop, Remove }

    /// <summary>The tokens of the running job.</summary>
    private sealed class Running : IDisposable
    {
        public CancellationTokenSource Cancel { get; } = new();
        public CancellationTokenSource Yield { get; } = new();
        public TaskCompletionSource Finished { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public StopReason Reason { get; set; }

        public void Dispose()
        {
            Cancel.Dispose();
            Yield.Dispose();
        }
    }

    private readonly IProjectStore _projects;
    private readonly IProfileStore _profiles;
    private readonly EngineService _engine;
    private readonly TranslationRun _run;
    private readonly ISleepBlocker _sleep;
    private readonly SettingsStore _settings;
    private readonly JobGate _gate;
    private readonly TimeProvider _time;
    private readonly string _rejectedFolder;
    private readonly ILogger<JobService> _logger;

    private readonly Lock _lock = new();
    private readonly Channel<bool> _wake = Channel.CreateBounded<bool>(
        new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });
    private readonly TranslationQueue _queue;
    private readonly string _queuePath;
    private Job? _pending; // the one trial, retranslation or repair that waits for its turn
    private Running? _running;
    private JobState? _current;
    private bool _exiting;

    public JobService(IProjectStore projects, IProfileStore profiles, EngineService engine, TranslationRun run,
        ISleepBlocker sleep, SettingsStore settings, JobGate gate, AppPaths paths, TimeProvider time,
        ILogger<JobService> logger)
    {
        (_projects, _profiles, _engine, _run, _sleep) = (projects, profiles, engine, run, sleep);
        (_settings, _gate, _time, _logger) = (settings, gate, time, logger);
        Changes = new ChangeNotifier("jobs", logger);
        _queuePath = paths.QueueJson;
        _rejectedFolder = paths.RejectedAnswers;
        (_queue, var note) = LoadQueue();
        if (note is not null) _logger.LogWarning("{Note}", note);
    }

    public ChangeNotifier Changes { get; }

    public JobState? Current
    {
        get { lock (_lock) return _current; }
    }

    public JobOutcome? LastOutcome { get; private set; }

    public bool IsRunning => Current is not null;

    public bool IsBusyWith(string slug) => Current?.Slug == slug;

    public QueueSnapshot Queue
    {
        get { lock (_lock) return new QueueSnapshot(_queue.Entries.ToList(), _queue.Paused, _queue.StartAt); }
    }

    /// <summary>A trial, retranslation or repair runs or waits for the current chunk.</summary>
    public bool IsInteractiveBusy
    {
        get { lock (_lock) return _pending is not null || _current is { Kind: not JobKind.Full }; }
    }

    /// <summary>A repair of this book waits for the current chunk to end.</summary>
    public bool IsRepairPending(string slug)
    {
        lock (_lock) return _pending is { Kind: JobKind.Repair } pending && pending.Slug == slug;
    }

    /// <summary>What an exit would interrupt, as a question for the user; null when nothing.</summary>
    public string? ExitQuestion
    {
        get
        {
            lock (_lock)
            {
                if (_current is not null || _pending is not null) return "A translation job is running. Stop it and exit?";
                return _queue.StartAt is { } at && _queue.Entries.Any(e => e.State == QueueEntryState.Waiting)
                    ? $"The queue waits to start at {at.LocalDateTime:ddd HH:mm}. Exit anyway?"
                    : null;
            }
        }
    }

    /// <summary>Puts the whole book at the end of the queue; changed settings are refused here, at the button.</summary>
    public QueueAddResult AddToQueue(string slug)
    {
        EnsureQueueable(slug);
        var result = QueueAddResult.AlreadyQueued;
        Change(queue => result = queue.Add(slug));
        return result;
    }

    /// <summary>
    /// Adds the book and sets the start time in one change: in two, the worker would start the book in between.
    /// </summary>
    public void Schedule(string slug, DateTimeOffset at)
    {
        EnsureQueueable(slug);
        Change(queue =>
        {
            queue.Add(slug);
            queue.Schedule(at);
        });
    }

    public void ScheduleQueue(DateTimeOffset at) => Change(queue => queue.Schedule(at));

    public void MoveUp(string slug) => Change(queue => queue.MoveUp(slug));

    public void MoveDown(string slug) => Change(queue => queue.MoveDown(slug));

    public void Retry(string slug)
    {
        EnsureQueueable(slug);
        Change(queue => queue.Retry(slug));
    }

    public void ResumeQueue() => Change(queue => queue.Resume());

    /// <summary>Pauses the queue; a running full run is stopped and waits at the head.</summary>
    public void PauseQueue() => Change(queue =>
    {
        queue.Pause();
        if (_current is { Kind: JobKind.Full }) End(StopReason.Pause);
    });

    /// <summary>The running book is stopped first; the queue goes on with the next one.</summary>
    public void RemoveFromQueue(string slug) => Change(queue =>
    {
        // The entry, not the current job: a trial of the same book must not decide this.
        if (_current is { Kind: JobKind.Full } job && job.Slug == slug) End(StopReason.Remove);
        else queue.Remove(slug);
    });

    /// <summary>The project is gone, so its entry goes too.</summary>
    public void Forget(string slug) => Change(queue =>
    {
        if (queue.Entries.Any(e => e.Slug == slug && e.State != QueueEntryState.Running)) queue.Remove(slug);
    });

    public void StartTrial(string slug, string profileId, int chunks) =>
        RequestTrial(slug, profileId, chunks, fromScratch: false);

    /// <summary>"Re-run": the trial of that profile starts from nothing.</summary>
    public void RerunTrial(string slug, string profileId, int chunks) =>
        RequestTrial(slug, profileId, chunks, fromScratch: true);

    private void RequestTrial(string slug, string profileId, int chunks, bool fromScratch)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(chunks);
        Profile(profileId);
        Request(new Job(slug, Load(slug).Title, JobKind.Trial, profileId, chunks, FromScratch: fromScratch));
    }

    public void Retranslate(string slug, ChunkId chunk)
    {
        var project = Load(slug);
        EnsureNoDrift(slug); // here, so the Review tab shows the refusal at the button
        Profile(project.ProfileId);
        Request(new Job(slug, project.Title, JobKind.Retranslate, project.ProfileId, Chunk: chunk));
    }

    /// <summary>Asks the open lines of the stored translation again.</summary>
    public void Repair(string slug)
    {
        var project = Load(slug);
        EnsureNoDrift(slug); // here, so the Review tab shows the refusal at the button
        Profile(project.ProfileId);
        Request(new Job(slug, project.Title, JobKind.Repair, project.ProfileId));
    }

    /// <summary>Stops the running trial, retranslation or repair; the queue goes on.</summary>
    public void Stop()
    {
        lock (_lock)
        {
            if (_current is null or { Kind: JobKind.Full }) return;
            End(StopReason.Stop);
        }
        Changes.Notify();
    }

    /// <summary>For the exit: nothing new starts and the running job is stopped. A start time is kept.</summary>
    public async Task CancelAndWaitAsync()
    {
        Task? finished;
        lock (_lock)
        {
            _exiting = true;
            _pending = null;
            finished = _running?.Finished.Task;
            if (_current is not null) End(_current.Kind == JobKind.Full ? StopReason.Pause : StopReason.Stop);
        }
        Changes.Notify();
        if (finished is not null) await Task.WhenAny(finished, Task.Delay(TimeSpan.FromSeconds(15)));
    }

    /// <summary>Settings changed since the project's run started; empty when there is nothing to protect.</summary>
    public IReadOnlyList<string> Drift(string slug)
    {
        var project = Load(slug);
        var paths = _projects.PathsFor(slug);
        // without a run there is nothing to compare, and a large string table need not be read
        if (RunManifest.Load(paths) is null) return [];
        var glossary = new RunPlan(project, paths, Profile(project.ProfileId)).ReadGlossary();
        return RunManifest.Drift(paths, RunFingerprint.Create(project, Profile(project.ProfileId), glossary,
            TranslationSources.LayoutHashOf(project, paths)));
    }

    /// <summary>Puts the run's settings back into the project. Returns what could not be restored.</summary>
    public IReadOnlyList<string> RestoreSettings(string slug)
    {
        EnsureIdle(slug);
        var paths = _projects.PathsFor(slug);
        var run = RunManifest.Load(paths) ?? throw new InvalidOperationException("There is no run to restore from.");
        var restored = RunRestore.From(run, Load(slug), _profiles.All(),
            project => TranslationSources.LayoutHashOf(project, paths));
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
            .Where(p => !IsBusyWith(p.Slug) && Queue.Entries.All(e => e.Slug != p.Slug))
            .Select(p => (Project: p, Run: RunManifest.Load(_projects.PathsFor(p.Slug))))
            .Where(x => x.Run is { Finished: null })
            .Select(x => (x.Project, x.Run!))
            .ToList();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        IDisposable? awaitingStart = null; // a computer that falls asleep before the start time never starts
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                var (job, running, wakeAt) = TakeNext();
                if (wakeAt is null)
                {
                    awaitingStart?.Dispose();
                    awaitingStart = null;
                }
                else awaitingStart ??= _sleep.Block("The translation queue waits for its start time");

                if (job is null)
                {
                    await SleepAsync(wakeAt, stoppingToken);
                    continue;
                }
                Changes.Notify();
                await ExecuteJobAsync(job, running!, stoppingToken);
            }
        }
        finally
        {
            awaitingStart?.Dispose();
        }
    }

    /// <summary>The next job, already current; or the time to wait for; or neither.</summary>
    private (Job? Job, Running? Running, DateTimeOffset? WakeAt) TakeNext()
    {
        lock (_lock)
        {
            if (_exiting) return default;
            var job = _pending;
            _pending = null;
            if (job is null)
            {
                var startAt = _queue.StartAt;
                var step = _queue.Next(_time.GetLocalNow());
                if (step is QueueStep.Start start) job = new Job(start.Slug, TitleOf(start.Slug), JobKind.Full);
                if (job is not null || startAt != _queue.StartAt) Save();
                if (step is QueueStep.WaitUntil wait) return (null, null, wait.At);
            }
            if (job is null) return default;

            _running = new Running();
            _current = new JobState(job.Slug, job.Title, job.Kind, JobPhase.StartingEngine, null);
            return (job, _running, null);
        }
    }

    /// <summary>
    /// Until something changes. Toward a start time in short naps against the clock: one long delay drifts when
    /// the machine was suspended.
    /// </summary>
    private async Task SleepAsync(DateTimeOffset? wakeAt, CancellationToken stoppingToken)
    {
        var nap = Timeout.InfiniteTimeSpan;
        if (wakeAt is { } at)
        {
            var left = at - _time.GetLocalNow();
            nap = TimeSpan.FromSeconds(15);
            if (left > TimeSpan.Zero && left < nap) nap = left;
        }

        using var timeout = new CancellationTokenSource(nap, _time);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken, timeout.Token);
        try { await _wake.Reader.ReadAsync(linked.Token); }
        catch (OperationCanceledException) { }
    }

    private async Task ExecuteJobAsync(Job job, Running running, CancellationToken stoppingToken)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken, running.Cancel.Token);
        var started = _time.GetTimestamp();
        JobOutcome? outcome;
        try
        {
            var yieldAt = job.Kind == JobKind.Full ? running.Yield.Token : CancellationToken.None;
            var (message, result) = await RunAsync(job, linked.Token, yieldAt);
            outcome = Outcome(job, true, message, started, result);
        }
        catch (RunYieldedException) when (!linked.IsCancellationRequested)
        {
            outcome = null; // not an end: the book continues after the trial
        }
        catch (OperationCanceledException) when (linked.IsCancellationRequested)
        {
            var message = running.Reason switch
            {
                StopReason.Pause => "Paused.",
                StopReason.Remove => "Removed from the queue.",
                _ => "Stopped.",
            };
            outcome = Outcome(job, false, message, started, null) with { Cancelled = true };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "The job of {Project} failed.", job.Slug);
            outcome = Outcome(job, false, ex.Message, started, null);
        }

        _logger.LogInformation("{Kind} job of {Project}: {Message}", job.Kind, job.Slug,
            outcome?.Message ?? "Stepped aside.");
        lock (_lock)
        {
            if (job.Kind == JobKind.Full) Settle(job.Slug, running.Reason, outcome);
            if (outcome is not null) LastOutcome = outcome;
            _current = null;
            _running = null;
            running.Dispose(); // under the lock: nobody cancels a disposed token
        }
        running.Finished.TrySetResult();
        Changes.Notify();
    }

    /// <summary>What the end of a full run means for its entry. Under the lock.</summary>
    private void Settle(string slug, StopReason reason, JobOutcome? outcome)
    {
        if (reason == StopReason.Remove) _queue.Remove(slug);
        else if (outcome is { Succeeded: true })
        {
            _queue.Succeeded(slug);
            if (reason == StopReason.Pause) _queue.Pause(); // asked while the output was written
        }
        else if (reason == StopReason.Pause) _queue.Interrupted(slug, pause: true);
        else if (outcome is null) _queue.Interrupted(slug, pause: false);
        else if (outcome.Cancelled) _queue.Interrupted(slug, pause: true); // the app is shutting down
        else _queue.Failed(slug, outcome.Message);
        Save();
    }

    private async Task<(string Message, RunResult? Result)> RunAsync(Job job, CancellationToken ct,
                                                                    CancellationToken yieldAt)
    {
        using var awake = _sleep.Block($"Translating {job.Title}");

        // Read now, not when the book was added: the project may have changed while it waited.
        var project = Load(job.Slug);
        var plan = new RunPlan(project, _projects.PathsFor(job.Slug), Profile(job.ProfileId ?? project.ProfileId),
            job.Limit, job.FromScratch);
        if (job.Kind is JobKind.Full or JobKind.Retranslate or JobKind.Repair) EnsureNoDrift(job.Slug);

        using var inside = _gate.Enter();
        bool needsModel = job.Kind switch
        {
            JobKind.Retranslate => true,
            JobKind.Repair => TranslationRun.NeedsRepair(plan), // a stale list must not start the engine
            _ => TranslationRun.NeedsModel(plan),
        };
        bool usesEngine = needsModel && !_settings.Current.FakeModel;

        void LogNote(RetryNote note) =>
            _logger.LogInformation("{Project} {Chunk}: {Text}", job.Slug, note.Chunk, note.Text);

        void SaveRejected(RejectedAnswer answer)
        {
            var file = RejectedAnswerFile.Write(
                _rejectedFolder, job.Slug, plan.IsTrial, answer, _time.GetLocalNow());
            if (file is null)
                _logger.LogWarning("{Project} {Chunk}: rejected answer not saved", job.Slug, answer.Chunk);
            else
                _logger.LogInformation("{Project} {Chunk}: rejected answer saved as {File}",
                    job.Slug, answer.Chunk, file);
        }

        for (int attempt = 1; ; attempt++)
        {
            bool wasReady = false; // only a failure mid-run is worth a restart, not a start that never worked
            try
            {
                if (usesEngine)
                {
                    // Nothing is translated while the engine starts, so a yield drops the start at once.
                    using var start = CancellationTokenSource.CreateLinkedTokenSource(ct, yieldAt);
                    try { await EnsureEngineAsync(plan.Profile, start.Token); }
                    catch (OperationCanceledException) when (yieldAt.IsCancellationRequested && !ct.IsCancellationRequested)
                    {
                        throw new RunYieldedException();
                    }
                    wasReady = true;
                }
                SetPhase(JobPhase.Translating);

                if (job.Chunk is { } chunk)
                {
                    await _run.RetranslateAsync(plan, chunk, ct, LogNote, SaveRejected);
                    return ($"Chunk {chunk} translated again.", null);
                }
                if (job.Kind == JobKind.Repair)
                {
                    var fix = await _run.RepairAsync(plan, new Report(p => Update(s => s with { Progress = p })), ct,
                        LogNote, SaveRejected);
                    return (fix.Chunks == 0
                        ? "Nothing to fix."
                        : $"Fixed {Plural.Of(fix.Chunks, "chunk")}: {Plural.Of(fix.Lines, "line")} asked again, " +
                          $"{fix.Failed} kept {(fix.Failed == 1 ? "its" : "their")} source text.",
                        null);
                }
                var result = await _run.ExecuteAsync(plan, new Report(p => Update(s => s with { Progress = p })), ct,
                    yieldAt, LogNote, SaveRejected);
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
                                       && ex is not RunYieldedException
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
        if (!_engine.IsReadyWith(profile)) SetPhase(JobPhase.StartingEngine);
        await _engine.StartAsync(profile, ct);
        if (_engine.IsReadyWith(profile)) return;
        var failure = _engine.Status.Failure;
        throw new InvalidOperationException($"The engine did not start. {failure?.Message} {failure?.Suggestion}".Trim());
    }

    private void EnsureQueueable(string slug)
    {
        Profile(Load(slug).ProfileId);
        if (!IsBusyWith(slug)) EnsureNoDrift(slug);
    }

    private void Request(Job job)
    {
        lock (_lock)
        {
            if (_exiting) throw new InvalidOperationException("The app is exiting.");
            if (_pending is not null || _current is { Kind: not JobKind.Full })
                throw new InvalidOperationException("A trial, retranslation or repair is already running.");
            _pending = job;
            if (_current is not null)
            {
                _running!.Yield.Cancel();
                if (_current.Phase != JobPhase.Stopping) _current = _current with { Phase = JobPhase.Yielding };
            }
        }
        Wake();
    }

    /// <summary>One change of the queue: under the lock, saved, and the worker told.</summary>
    private void Change(Action<TranslationQueue> change)
    {
        lock (_lock)
        {
            change(_queue);
            Save();
        }
        Wake();
    }

    private void Wake()
    {
        _wake.Writer.TryWrite(true);
        Changes.Notify();
    }

    /// <summary>Under the lock, with a job running.</summary>
    private void End(StopReason reason)
    {
        _running!.Reason = reason;
        _current = _current! with { Phase = JobPhase.Stopping };
        _running.Cancel.Cancel();
    }

    /// <summary>Yielding and Stopping say more than the phase the job is in.</summary>
    private void SetPhase(JobPhase phase) =>
        Update(s => s.Phase == JobPhase.Yielding ? s : s with { Phase = phase });

    private void Update(Func<JobState, JobState> change)
    {
        lock (_lock)
        {
            if (_current is null || _current.Phase == JobPhase.Stopping) return;
            _current = change(_current);
        }
        Changes.Notify();
    }

    private (TranslationQueue Queue, string? Note) LoadQueue()
    {
        try { return QueueFile.Load(_queuePath, _time.GetLocalNow()); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogError(ex, "The queue file {Path} could not be read.", _queuePath);
            return (new TranslationQueue(), null);
        }
    }

    /// <summary>A failed save is logged; it never stops a job.</summary>
    private void Save()
    {
        try { QueueFile.Save(_queuePath, _queue); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogError(ex, "The queue was not saved to {Path}.", _queuePath);
        }
    }

    /// <summary>The slug stands in for a project that cannot be read; the job then fails with the reason.</summary>
    private string TitleOf(string slug)
    {
        try { return _projects.Load(slug)?.Title ?? slug; }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "The project {Project} could not be read.", slug);
            return slug;
        }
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
