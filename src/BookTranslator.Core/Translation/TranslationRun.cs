using BookTranslator.Core.Books;
using BookTranslator.Core.Engine;
using BookTranslator.Core.Languages;
using BookTranslator.Core.Projects;

namespace BookTranslator.Core.Translation;

/// <summary>
/// A run to execute. With a <see cref="Limit"/> it is a trial of the first chunks; <see cref="FromScratch"/>
/// throws that trial's chunks away first.
/// </summary>
public sealed record RunPlan(TranslationProject Project, ProjectPaths Paths, ModelProfile Profile, int? Limit = null,
                             bool FromScratch = false, UserLanguages? Reader = null)
{
    public bool IsTrial => Limit is not null;
    public string ChunkFolder => IsTrial ? Paths.Trial(Profile.Id) : Paths.Chunks;
}

/// <summary>
/// <see cref="Total"/> is what this job covers: the whole book, or the chunks of a trial.
/// <see cref="Chunk"/> is empty in the report sent before the first chunk.
/// </summary>
public sealed record RunProgress(int Completed, int Total, string Chunk, double? TokensPerSecond,
                                 TimeSpan? Remaining, int Retries, DateTimeOffset? Finish = null);

public sealed record RunResult(bool IsTrial, int Completed, int Total, int Translated, int Retries,
                               double? AverageTokensPerSecond, IReadOnlyDictionary<string, string> Warnings,
                               OutputFiles? Output, string? TitleNote = null, int NotTranslated = 0,
                               string? ReadNote = null)
{
    public string Summary => (IsTrial ? $"trial {Completed}/{Total}" : $"{Completed}/{Total} chunks")
                             + (NotTranslated == 0 ? "" : $", {NotTranslated} not translated");
}

/// <summary>A retry, or another turn of a chunk's translation worth a log line.</summary>
public sealed record RetryNote(ChunkId Chunk, string Text);

public sealed class SettingsDriftException(IReadOnlyList<string> changed)
    : Exception($"Settings changed since the run started: {string.Join(", ", changed)}")
{
    public IReadOnlyList<string> Changed { get; } = changed;
}

/// <summary>A run stepped aside between two chunks; every finished chunk is kept and no output is written.</summary>
public sealed class RunYieldedException() : OperationCanceledException("The run stepped aside.");

public sealed class TranslationRun(ILlmClient llm, RetryPolicy retry, TimeProvider time)
{
    /// <summary>Starts the warning of a chunk that kept its source text.</summary>
    private const string NotTranslated = "Not translated, the source text is kept";

    /// <summary>This many chunks in a row without a usable answer fail the run.</summary>
    private const int FailuresInARow = 3;

    /// <summary>True when the run still needs the model, i.e. the engine has to be up.</summary>
    public static bool NeedsModel(RunPlan plan)
    {
        var chunks = TranslationSources.Load(plan.Project, plan.Paths).Chunks;
        var store = new ChunkStore(plan.ChunkFolder);
        var warnings = RunManifest.WarningsOf(plan.Paths);
        return chunks.Take(plan.Limit ?? chunks.Count).Any(c => plan.FromScratch || Unanswered(plan, store, c.Id, warnings));
    }

    /// <summary>
    /// A chunk the run asks the model for: not stored, or, in a full run, stored with the source text it kept.
    /// </summary>
    private static bool Unanswered(RunPlan plan, ChunkStore store, ChunkId id,
                                   IReadOnlyDictionary<string, string> warnings) =>
        !store.Exists(id)
        || !plan.IsTrial && RunManifest.WarningOf(warnings, id)?.StartsWith(NotTranslated, StringComparison.Ordinal) == true;

    /// <summary>True when a repair of the run still has a line to ask the model for.</summary>
    public static bool NeedsRepair(RunPlan plan)
    {
        var (_, repairer) = LoadRepairable(plan);
        return OpenSuspects(plan, repairer).Count > 0;
    }

    private static (ITranslationSource Source, ILineRepairer Repairer) LoadRepairable(RunPlan plan)
    {
        if (plan.IsTrial) throw new InvalidOperationException("Only the full run can be fixed, not a trial.");
        var source = TranslationSources.Load(plan.Project, plan.Paths);
        return source is ILineRepairer repairer
            ? (source, repairer)
            : throw new InvalidOperationException("Only a string table can be fixed line by line.");
    }

    /// <summary>The suspect lines a repair asks for: neither kept before nor accepted.</summary>
    private static List<SuspectLine> OpenSuspects(RunPlan plan, ILineRepairer repairer) => repairer
        .FindSuspects(new ChunkStore(plan.ChunkFolder), RunManifest.WarningsOf(plan.Paths))
        .Where(s => s.Open)
        .ToList();

    /// <param name="yieldAt">Checked only before a chunk that needs the model, so a running request is never cut.</param>
    /// <param name="notes">Told of every retry and of every switch to asking strings one by one.</param>
    /// <param name="rejected">Given every string table answer refused or salvaged for its numbering.</param>
    public async Task<RunResult> ExecuteAsync(RunPlan plan, IProgress<RunProgress>? progress, CancellationToken ct,
                                              CancellationToken yieldAt = default, Action<RetryNote>? notes = null,
                                              Action<RejectedAnswer>? rejected = null)
    {
        var source = TranslationSources.Load(plan.Project, plan.Paths);
        var store = PrepareStore(plan);
        var glossary = GlossaryFile.Read(plan.Paths);
        var project = WithSavedTitle(plan);
        var manifest = plan.IsTrial ? null : OpenManifest(plan, glossary, source);

        var planned = source.Chunks.Take(plan.Limit ?? source.Chunks.Count).ToList();
        // Chunks differ a lot in size (a title page is a few words), so the estimate goes by words, not by chunks.
        var state = new RunState(time, project, manifest);
        int remainingWords = planned.Where(c => Unanswered(plan, store, c.Id, state.Warnings)).Sum(c => c.Words);
        progress?.Report(new RunProgress(0, planned.Count, "", null, null, 0));

        foreach (var chunk in source.Chunks)
        {
            ct.ThrowIfCancellationRequested();
            if (state.Completed >= plan.Limit) break;
            string text;
            if (!Unanswered(plan, store, chunk.Id, state.Warnings))
                text = store.Read(chunk.Id);
            else
            {
                if (yieldAt.IsCancellationRequested) throw new RunYieldedException();
                bool again = store.Exists(chunk.Id); // kept by an earlier run
                var job = Job(plan, glossary, chunk, state.Previous, notes, rejected, () => state.Retries++);
                await ProposeTitleOnceAsync(plan, source, state, glossary, job.OnRetry, ct);
                // the estimate goes by the time the model calls took: the model load and the title proposal before the
                // first chunk would make every word look slower than it is
                var modelStarted = time.GetTimestamp();
                string? warning;
                try
                {
                    var result = await source.Translator.TranslateAsync(job, ct);
                    (text, warning) = (result.Text, result.Warning);
                    state.Count(result);
                    state.FailedInARow = 0;
                }
                catch (BadAnswerException ex)
                {
                    // one chunk the model cannot answer does not stop the book; several in a row mean a broken setup.
                    // A chunk asked again does not count, so running again always gets further.
                    if (!again && ++state.FailedInARow >= FailuresInARow) throw NoUsableAnswer(plan, ex);
                    (text, warning) = (chunk.Text, $"{NotTranslated}: {ex.Message}");
                    job.OnNote($"not translated, the source text is kept ({ex.Message})");
                    state.Kept++;
                }
                state.Meter.Add(chunk.Words, time.GetElapsedTime(modelStarted));
                RunManifest.SetWarning(state.Warnings, chunk.Id, warning);
                store.Write(chunk.Id, text);
                remainingWords -= chunk.Words;
            }

            state.Previous = AsContext(chunk, text);
            state.Completed++;
            AdvanceManifest(plan, state);
            progress?.Report(ProgressOf(state, chunk, planned.Count, remainingWords));
        }

        return Finish(plan, source, store, state);
    }

    /// <summary>A chunk stored as its source text was not translated, so the next one gets no previous passage.</summary>
    private static string? AsContext(SourceChunk chunk, string stored) => stored == chunk.Text ? null : stored;

    private static InvalidOperationException NoUsableAnswer(RunPlan plan, BadAnswerException last) => new(
        $"{FailuresInARow} chunks in a row got no usable answer. {last.Message} Finished chunks are kept. " +
        (plan.IsTrial
            ? "Try another profile; \"Re-run from scratch\" asks every chunk again."
            : "Add the book to the queue again (Run tab). If it stops again, check the profile with a trial; a changed " +
              "model, prompt, temperature or thinking setting needs \"Reset run\", which translates the whole book again."),
        last);

    private static ChunkStore PrepareStore(RunPlan plan)
    {
        if (plan is { FromScratch: true, IsTrial: false })
            throw new InvalidOperationException("Only a trial is run again from scratch; a full run is reset.");
        var store = new ChunkStore(plan.ChunkFolder);
        if (plan.FromScratch) store.Clear();
        else store.CleanupTemp();
        return store;
    }

    /// <summary>A book's title is proposed before the first chunk that needs the model, when it has none yet.</summary>
    private async Task ProposeTitleOnceAsync(RunPlan plan, ITranslationSource source, RunState state, string? glossary,
                                             Action<int, Exception> onRetry, CancellationToken ct)
    {
        if (state.Translated + state.Kept > 0 || !source.ProposesTitle
            || !string.IsNullOrWhiteSpace(state.Project.TranslatedTitle)) return;
        // A placeholder would be translated faithfully ("Untitled"), so it is not sent at all.
        if (SourceTitle.IsPlaceholder(source.Title))
            state.TitleNote = NoUsableTitle(source.Title);
        else
            (state.Project, state.TitleNote) = await ProposeTitleAsync(
                plan, state.Project, source.Title, PromptStrategies.For(plan.Profile.Request.Prompt), glossary, onRetry, ct);
    }

    private static void AdvanceManifest(RunPlan plan, RunState state)
    {
        if (state.Manifest is not { } manifest) return;
        state.Manifest = manifest with
        {
            CompletedChunks = state.Completed,
            Retries = state.RetriesBefore + state.Retries,
            AverageTokensPerSecond = state.AverageSpeed ?? manifest.AverageTokensPerSecond,
        };
        state.Manifest.Save(plan.Paths);
    }

    private RunProgress ProgressOf(RunState state, SourceChunk chunk, int total, int remainingWords)
    {
        var (remaining, finish) = state.Meter.Estimate(remainingWords);
        return new RunProgress(state.Completed, total, chunk.Id.ToString(), state.Speed,
            remaining, state.Retries, finish);
    }

    /// <summary>The output first, then the run is marked finished.</summary>
    private RunResult Finish(RunPlan plan, ITranslationSource source, ChunkStore store, RunState state)
    {
        var output = plan.IsTrial ? null : source.WriteOutput(state.Project, plan.Paths, store);
        if (state.Manifest is { } manifest)
        {
            state.Manifest = manifest with { Finished = time.GetLocalNow() };
            state.Manifest.Save(plan.Paths);
        }
        return new RunResult(plan.IsTrial, state.Completed, source.Chunks.Count, state.Translated, state.Retries,
            state.AverageSpeed, state.Warnings, output, state.TitleNote, state.Kept,
            source.ReadNote);
    }

    /// <summary>
    /// A title saved by an earlier part of the same job (before an engine restart) is used, not asked for again.
    /// The UI cannot save a project while a job of it exists, so project.json holds nothing newer than that.
    /// </summary>
    private static TranslationProject WithSavedTitle(RunPlan plan) =>
        string.IsNullOrWhiteSpace(plan.Project.TranslatedTitle)
        && Json.Read<TranslationProject>(plan.Paths.ProjectJson)?.TranslatedTitle is { } saved
            ? plan.Project with { TranslatedTitle = saved }
            : plan.Project;

    private static string NoUsableTitle(string title) =>
        $"The book has no usable title (the source says \"{title}\"), so no translated title was proposed. " +
        "Type it on the Source tab; the trial's first chunk usually holds the title page.";

    /// <summary>
    /// Asks the model for the book's title in the target language and saves an acceptable answer in project.json
    /// at once. A bad answer or a failed request is reported in the note; it never fails the run.
    /// </summary>
    private async Task<(TranslationProject Project, string? Note)> ProposeTitleAsync(
        RunPlan plan, TranslationProject project, string originalTitle, IPromptStrategy strategy, string? glossary,
        Action<int, Exception> onRetry, CancellationToken ct)
    {
        var messages = strategy.Build(new TranslationRequest(originalTitle, null, project.From, project.To, glossary));
        var limit = OutputLimit.For(originalTitle, plan.Profile.Request);
        string? answer;
        try
        {
            var paragraphs = await retry.ExecuteAsync(async token =>
                ResponseCleaner.Clean((await llm.ChatAsync(messages, plan.Profile.Request, limit, token)).Text),
                onRetry, ct);
            answer = TitleAnswer.Accept(paragraphs, originalTitle, out var rejection);
            if (answer is null) return (project, $"The translated title was dropped: {rejection}");
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            return (project, $"The title request failed: {ex.Message}");
        }

        var titled = project with { TranslatedTitle = answer };
        Json.Write(plan.Paths.ProjectJson, titled);
        return (titled, null);
    }

    /// <summary>Translates one chunk again, with the chunk before it as context.</summary>
    public async Task RetranslateAsync(RunPlan plan, ChunkId id, CancellationToken ct, Action<RetryNote>? notes = null,
                                       Action<RejectedAnswer>? rejected = null)
    {
        var source = TranslationSources.Load(plan.Project, plan.Paths);
        var chunks = source.Chunks;
        int index = chunks.ToList().FindIndex(c => c.Id == id);
        if (index < 0) throw new ArgumentException($"There is no chunk {id}.", nameof(id));
        if (!plan.IsTrial) TranslationSources.EnsureSameLayout(source, plan.Paths);

        var store = new ChunkStore(plan.ChunkFolder);
        var previous = index > 0 && store.Exists(chunks[index - 1].Id)
            ? AsContext(chunks[index - 1], store.Read(chunks[index - 1].Id))
            : null;
        var result = await source.Translator.TranslateAsync(
            Job(plan, GlossaryFile.Read(plan.Paths), chunks[index], previous, notes, rejected, () => { }), ct);
        store.Write(id, result.Text);

        if (!plan.IsTrial) RunManifest.SetWarning(plan.Paths, id, result.Warning);
    }

    /// <summary>
    /// Asks the suspect lines of the stored translation again and writes each chunk as soon as it is done, so a
    /// stopped repair continues by checking again. The run's retry count stays as it is.
    /// </summary>
    public async Task<RepairResult> RepairAsync(RunPlan plan, IProgress<RunProgress>? progress, CancellationToken ct,
                                                Action<RetryNote>? notes = null, Action<RejectedAnswer>? rejected = null)
    {
        var (source, repairer) = LoadRepairable(plan);
        var store = new ChunkStore(plan.ChunkFolder);
        var found = OpenSuspects(plan, repairer);
        var chunks = found.GroupBy(s => s.Chunk).ToList();
        if (chunks.Count == 0) return new RepairResult(0, 0, 0);

        var glossary = GlossaryFile.Read(plan.Paths);
        int completed = 0, asked = 0, failed = 0, retries = 0;
        int total = chunks.Count, pending = found.Count;
        var meter = new ProgressMeter(time); // only the repair requests count, not the reading and writing around them
        progress?.Report(new RunProgress(0, chunks.Count, "", null, null, 0));
        foreach (var group in chunks)
        {
            ct.ThrowIfCancellationRequested();
            var id = group.Key;
            var chunk = source.Chunks.Single(c => c.Id == id);
            var warning = RunManifest.WarningOf(RunManifest.WarningsOf(plan.Paths), id);
            var modelStarted = time.GetTimestamp();
            var result = store.Exists(id)
                ? await repairer.RepairAsync(
                    Job(plan, glossary, chunk, null, notes, rejected, () => retries++), store.Read(id), warning, ct)
                : new ChunkRepair("", warning, 0, 0); // deleted since the check
            meter.Add(result.Asked, time.GetElapsedTime(modelStarted));
            pending -= group.Count();
            if (result.Asked == 0)
                total--; // nothing to ask any more: accepted, edited, broken or gone since the repair started
            else
            {
                store.Write(id, result.Text);
                // read again: the request took a while
                RunManifest.SetWarning(plan.Paths, id, result.Warning);
                completed++;
                asked += result.Asked;
                failed += result.Failed;
            }
            // the lines take about the same time each, the chunks do not hold the same number of them
            var (remaining, finish) = meter.Estimate(pending);
            progress?.Report(new RunProgress(completed, total, id.ToString(), null, remaining, retries, finish));
        }
        return new RepairResult(completed, asked, failed);
    }

    private ChunkJob Job(RunPlan plan, string? glossary, SourceChunk chunk, string? previous, Action<RetryNote>? notes,
                         Action<RejectedAnswer>? rejected, Action count) =>
        new(chunk, previous, plan.Project.From, plan.Project.To, glossary, plan.Profile, llm, retry,
            (attempt, ex) =>
            {
                count();
                notes?.Invoke(new RetryNote(chunk.Id, $"retry {attempt} ({ex.Message})"));
            },
            text => notes?.Invoke(new RetryNote(chunk.Id, text)),
            rejected)
        {
            Reader = plan.Reader ?? UserLanguages.Empty,
        };

    private RunManifest OpenManifest(RunPlan plan, string? glossary, ITranslationSource source)
    {
        var fingerprint = RunFingerprint.Create(plan.Project, plan.Profile, glossary, source.LayoutHash);
        var existing = RunManifest.Load(plan.Paths);
        if (existing is not null && existing.Fingerprint.Diff(fingerprint) is { Count: > 0 } changed)
            throw new SettingsDriftException(changed);

        var manifest = (existing ?? new RunManifest { Fingerprint = fingerprint, Glossary = glossary, Started = time.GetLocalNow() })
            with { TotalChunks = source.Chunks.Count, Finished = null };
        manifest.Save(plan.Paths);
        return manifest;
    }

    /// <summary>What the loop of one run has done so far.</summary>
    private sealed class RunState(TimeProvider time, TranslationProject project, RunManifest? manifest)
    {
        private double _speedSum;
        private int _speedCount;
        private long _tokens;
        private readonly long _started = time.GetTimestamp();

        public TranslationProject Project { get; set; } = project;
        public RunManifest? Manifest { get; set; } = manifest;
        // the manifest's own dictionary: it is saved with every Manifest replacement
        public Dictionary<string, string> Warnings { get; } = manifest?.Warnings ?? [];
        public int RetriesBefore { get; } = manifest?.Retries ?? 0;
        public ProgressMeter Meter { get; } = new(time);
        public string? TitleNote { get; set; }
        public string? Previous { get; set; }
        public int Completed { get; set; }
        public int Retries { get; set; }
        public int Translated { get; private set; }
        /// <summary>The chunks of this run that kept their source text.</summary>
        public int Kept { get; set; }
        /// <summary>The chunks asked for the first time that got no usable answer one after another.</summary>
        public int FailedInARow { get; set; }
        public double? AverageSpeed => _speedCount > 0 ? _speedSum / _speedCount : null;

        /// <summary>The average the model reported, else the tokens over the time the run has taken so far.</summary>
        public double? Speed
        {
            get
            {
                if (AverageSpeed is { } average) return average;
                var elapsed = time.GetElapsedTime(_started);
                return Translated > 0 && elapsed.TotalSeconds > 0 ? _tokens / elapsed.TotalSeconds : null;
            }
        }

        /// <summary>A chunk the model translated in this run.</summary>
        public void Count(ChunkTranslation result)
        {
            Translated++;
            _tokens += result.CompletionTokens;
            if (result.TokensPerSecond is not double speed) return;
            _speedSum += speed;
            _speedCount++;
        }
    }
}
