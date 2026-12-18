using BookTranslator.Core.Engine;
using BookTranslator.Core.Platform;
using BookTranslator.Core.Projects;
using BookTranslator.Core.Translation;
using Microsoft.Extensions.Logging;

namespace BookTranslator.Core.Jobs;

/// <summary>One job to execute.</summary>
public sealed record JobRequest(string Slug, string Title, JobKind Kind, string? ProfileId = null, int? Limit = null,
                                ChunkId? Chunk = null, bool FromScratch = false);

/// <summary>
/// Executes one job: plans the run, gets the engine ready, runs it, and restarts a failed engine once. The queue,
/// and what the end of a job means for it, are <see cref="JobService"/>'s.
/// </summary>
public sealed class JobRunner(IProjectStore projects, IProfileStore profiles, RunSettings settings,
    ILlamaServerHost engine, TranslationRun run, ISleepBlocker sleep, JobOptions options, JobGate gate,
    TimeProvider time, ILogger<JobRunner> logger)
{
    /// <summary>
    /// The message the job ends with, and the result of a full run or a trial. Every other end leaves as an exception.
    /// </summary>
    /// <param name="phase">Told when the job starts the engine and when it starts translating.</param>
    /// <exception cref="RunYieldedException">The run stepped aside as <paramref name="yieldAt"/> asked.</exception>
    public async Task<(string Message, RunResult? Result)> RunAsync(JobRequest job, Action<JobPhase> phase,
        IProgress<RunProgress> progress, CancellationToken ct, CancellationToken yieldAt)
    {
        using var awake = sleep.Block($"Translating {job.Title}");

        // Read now, not when the book was added: the project may have changed while it waited.
        var project = projects.Existing(job.Slug);
        var plan = new RunPlan(project, projects.PathsFor(job.Slug), profiles.Existing(job.ProfileId ?? project.ProfileId),
            job.Limit, job.FromScratch, options.Languages());
        if (job.Kind is JobKind.Full or JobKind.Retranslate or JobKind.Repair) settings.EnsureNoDrift(job.Slug);

        using var inside = gate.Enter();
        bool needsModel = job.Kind switch
        {
            JobKind.Retranslate => true,
            JobKind.Repair => TranslationRun.NeedsRepair(plan), // a stale list must not start the engine
            _ => TranslationRun.NeedsModel(plan),
        };
        bool usesEngine = needsModel && !options.FakeModel();

        void LogNote(RetryNote note) =>
            logger.LogInformation("{Project} {Chunk}: {Text}", job.Slug, note.Chunk, note.Text);

        void SaveRejected(RejectedAnswer answer)
        {
            var file = RejectedAnswerFile.Write(
                options.RejectedFolder, job.Slug, plan.IsTrial, answer, time.GetLocalNow());
            if (file is null)
                logger.LogWarning("{Project} {Chunk}: rejected answer not saved", job.Slug, answer.Chunk);
            else
                logger.LogInformation("{Project} {Chunk}: rejected answer saved as {File}",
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
                    try { await EnsureEngineAsync(plan.Profile, phase, start.Token); }
                    catch (OperationCanceledException) when (yieldAt.IsCancellationRequested && !ct.IsCancellationRequested)
                    {
                        throw new RunYieldedException();
                    }
                    wasReady = true;
                }
                phase(JobPhase.Translating);

                if (job.Kind == JobKind.Retranslate)
                {
                    var chunk = job.Chunk ?? throw new InvalidOperationException("A retranslation names its chunk.");
                    await run.RetranslateAsync(plan, chunk, ct, LogNote, SaveRejected);
                    return ($"Chunk {chunk} translated again.", null);
                }
                if (job.Kind == JobKind.Repair)
                {
                    var fix = await run.RepairAsync(plan, progress, ct, LogNote, SaveRejected);
                    return (fix.Chunks == 0
                        ? "Nothing to fix."
                        : $"Fixed {Plural.Of(fix.Chunks, "chunk")}: {Plural.Of(fix.Lines, "line")} handled again, " +
                          $"{fix.Failed} still not translated.",
                        null);
                }
                var result = await run.ExecuteAsync(plan, progress, ct, yieldAt, LogNote, SaveRejected);
                if (result.TitleNote is { } titleNote)
                    logger.LogWarning("{Project}: {Note}", job.Slug, titleNote);
                if (result.ReadNote is { } readNote)
                    logger.LogInformation("{Project}: {Note}", job.Slug, readNote);
                OutputLog.Write(logger, job.Slug, result.Output);
                return ($"Done: {result.Summary}.", result);
            }
            catch (Exception ex) when (wasReady && attempt == 1 && !ct.IsCancellationRequested
                                       && ex is not RunYieldedException
                                       && engine.Status.State == EngineState.Failed)
            {
                // The run resumes from its chunk files after the restart, a re-run from scratch included.
                plan = plan with { FromScratch = false };
                logger.LogWarning(ex, "The engine failed during the job; restarting it once.");
            }
        }
    }

    private async Task EnsureEngineAsync(ModelProfile profile, Action<JobPhase> phase, CancellationToken ct)
    {
        // Always asked: only the host knows whether the ready server still matches the profile (it may have been
        // edited since), and it returns at once when it does.
        if (!engine.IsReadyWith(profile)) phase(JobPhase.StartingEngine);
        await engine.StartAsync(profile, ct);
        if (engine.IsReadyWith(profile)) return;
        var failure = engine.Status.Failure;
        throw new InvalidOperationException($"The engine did not start. {failure?.Message} {failure?.Suggestion}".Trim());
    }
}
