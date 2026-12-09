using BookTranslator.Core.Books;
using BookTranslator.Core.Engine;
using BookTranslator.Core.Projects;

namespace BookTranslator.Core.Translation;

/// <summary>
/// A run to execute. With a <see cref="Limit"/> it is a trial of the first chunks; <see cref="FromScratch"/>
/// throws that trial's chunks away first.
/// </summary>
public sealed record RunPlan(TranslationProject Project, ProjectPaths Paths, ModelProfile Profile, int? Limit = null,
                             bool FromScratch = false)
{
    public bool IsTrial => Limit is not null;
    public string ChunkFolder => IsTrial ? Paths.Trial(Profile.Id) : Paths.Chunks;
    public string? ReadGlossary() => File.Exists(Paths.Glossary) ? File.ReadAllText(Paths.Glossary) : null;
}

/// <summary>
/// <see cref="Total"/> is what this job covers: the whole book, or the chunks of a trial.
/// <see cref="Chunk"/> is empty in the report sent before the first chunk.
/// </summary>
public sealed record RunProgress(int Completed, int Total, string Chunk, double? TokensPerSecond,
                                 TimeSpan? Remaining, int Retries);

public sealed record RunResult(bool IsTrial, int Completed, int Total, int Translated, int Retries,
                               double? AverageTokensPerSecond, IReadOnlyDictionary<string, string> Warnings,
                               OutputFiles? Output, string? TitleNote = null)
{
    public string Summary => IsTrial ? $"trial {Completed}/{Total}" : $"{Completed}/{Total} chunks";
}

public sealed class SettingsDriftException(IReadOnlyList<string> changed)
    : Exception($"Settings changed since the run started: {string.Join(", ", changed)}")
{
    public IReadOnlyList<string> Changed { get; } = changed;
}

/// <summary>A run stepped aside between two chunks; every finished chunk is kept and no output is written.</summary>
public sealed class RunYieldedException() : OperationCanceledException("The run stepped aside.");

public sealed class TranslationRun(ILlmClient llm, RetryPolicy retry, TimeProvider time)
{
    private const int ContextParagraphs = 2;

    /// <summary>True when the run still needs the model, i.e. the engine has to be up.</summary>
    public static bool NeedsModel(RunPlan plan)
    {
        var chunks = ChunkedBook.Load(plan.Project, plan.Paths).Chunks;
        var store = new ChunkStore(plan.ChunkFolder);
        return chunks.Take(plan.Limit ?? chunks.Count).Any(c => plan.FromScratch || !store.Exists(c.Id));
    }

    /// <param name="yieldAt">Checked only before a chunk that needs the model, so a running request is never cut.</param>
    public async Task<RunResult> ExecuteAsync(RunPlan plan, IProgress<RunProgress>? progress, CancellationToken ct,
                                              CancellationToken yieldAt = default)
    {
        var book = ChunkedBook.Load(plan.Project, plan.Paths);
        if (plan is { FromScratch: true, IsTrial: false })
            throw new InvalidOperationException("Only a trial is run again from scratch; a full run is reset.");
        var store = new ChunkStore(plan.ChunkFolder);
        if (plan.FromScratch) store.Clear();
        else store.CleanupTemp();

        var glossary = plan.ReadGlossary();
        var project = WithSavedTitle(plan);
        string? titleNote = null;
        var manifest = plan.IsTrial ? null : OpenManifest(plan, glossary, book.Chunks.Count);
        var warnings = manifest?.Warnings ?? [];
        int retriesBefore = manifest?.Retries ?? 0;
        var strategy = PromptStrategies.For(plan.Profile.Request.Prompt);

        var planned = book.Chunks.Take(plan.Limit ?? book.Chunks.Count).ToList();
        int completed = 0, translated = 0, retries = 0;
        // Chunks differ a lot in size (a title page is a few words), so the estimate goes by words, not by chunks.
        int translatedWords = 0, remainingWords = planned.Where(c => !store.Exists(c.Id)).Sum(c => Chunker.CountWords(c.Text));
        long tokens = 0;
        double speedSum = 0;
        int speedCount = 0;
        string? previous = null;
        var started = time.GetTimestamp();
        progress?.Report(new RunProgress(0, planned.Count, "", null, null, 0));

        foreach (var chunk in book.Chunks)
        {
            ct.ThrowIfCancellationRequested();
            string text;
            if (store.Exists(chunk.Id))
            {
                if (completed >= plan.Limit) break;
                text = store.Read(chunk.Id);
            }
            else
            {
                if (completed >= plan.Limit) break;
                if (yieldAt.IsCancellationRequested) throw new RunYieldedException();
                if (translated == 0 && string.IsNullOrWhiteSpace(project.TranslatedTitle))
                {
                    // A placeholder would be translated faithfully ("Untitled"), so it is not sent at all.
                    if (SourceTitle.IsPlaceholder(book.Book.Title))
                        titleNote = NoUsableTitle(book.Book.Title);
                    else
                        (project, titleNote) = await ProposeTitleAsync(
                            plan, project, book.Book.Title, strategy, glossary, () => retries++, ct);
                }
                var (paragraphs, result) = await TranslateAsync(plan, strategy, glossary, chunk, previous,
                    () => retries++, ct);
                text = string.Join("\n\n", paragraphs);
                SetWarning(warnings, chunk, paragraphs.Count);
                store.Write(chunk.Id, text);
                translated++;
                var words = Chunker.CountWords(chunk.Text);
                translatedWords += words;
                remainingWords -= words;
                tokens += result.CompletionTokens;
                if (result.TokensPerSecond is double speed) { speedSum += speed; speedCount++; }
            }

            previous = Tail(text);
            completed++;
            double? average = speedCount > 0 ? speedSum / speedCount : null;
            if (manifest is not null)
            {
                manifest = manifest with
                {
                    CompletedChunks = completed,
                    Retries = retriesBefore + retries,
                    AverageTokensPerSecond = average ?? manifest.AverageTokensPerSecond,
                };
                manifest.Save(plan.Paths);
            }

            var elapsed = time.GetElapsedTime(started);
            progress?.Report(new RunProgress(completed, planned.Count, chunk.Id.ToString(),
                average ?? (translated > 0 && elapsed.TotalSeconds > 0 ? tokens / elapsed.TotalSeconds : null),
                translatedWords > 0 ? elapsed / translatedWords * remainingWords : null,
                retries));
        }

        var output = plan.IsTrial ? null : OutputBuilder.Write(book, project, plan.Paths);
        if (manifest is not null)
        {
            manifest = manifest with { Finished = time.GetLocalNow() };
            manifest.Save(plan.Paths);
        }
        return new RunResult(plan.IsTrial, completed, book.Chunks.Count, translated, retries,
            speedCount > 0 ? speedSum / speedCount : null, warnings, output, titleNote);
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
        Action onRetry, CancellationToken ct)
    {
        var messages = strategy.Build(new TranslationRequest(originalTitle, null, project.From, project.To, glossary));
        string? answer;
        try
        {
            var paragraphs = await retry.ExecuteAsync(async token =>
                ResponseCleaner.Clean((await llm.ChatAsync(messages, plan.Profile.Request, token)).Text),
                (_, _) => onRetry(), ct);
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
    public async Task RetranslateAsync(RunPlan plan, ChunkId id, CancellationToken ct)
    {
        var chunks = ChunkedBook.Load(plan.Project, plan.Paths).Chunks;
        int index = chunks.ToList().FindIndex(c => c.Id == id);
        if (index < 0) throw new ArgumentException($"There is no chunk {id}.", nameof(id));

        var store = new ChunkStore(plan.ChunkFolder);
        var previous = index > 0 && store.Exists(chunks[index - 1].Id) ? Tail(store.Read(chunks[index - 1].Id)) : null;
        var (paragraphs, _) = await TranslateAsync(plan, PromptStrategies.For(plan.Profile.Request.Prompt),
            plan.ReadGlossary(), chunks[index], previous, () => { }, ct);
        store.Write(id, string.Join("\n\n", paragraphs));

        if (!plan.IsTrial && RunManifest.Load(plan.Paths) is { } manifest)
        {
            SetWarning(manifest.Warnings, chunks[index], paragraphs.Count);
            manifest.Save(plan.Paths);
        }
    }

    private async Task<(IReadOnlyList<string> Paragraphs, LlmResult Result)> TranslateAsync(
        RunPlan plan, IPromptStrategy strategy, string? glossary, SourceChunk chunk, string? previous,
        Action onRetry, CancellationToken ct)
    {
        var messages = strategy.Build(new TranslationRequest(
            chunk.Text, previous, plan.Project.From, plan.Project.To, glossary));
        return await retry.ExecuteAsync(async token =>
        {
            var result = await llm.ChatAsync(messages, plan.Profile.Request, token);
            return (ResponseCleaner.Clean(result.Text), result);
        }, (_, _) => onRetry(), ct);
    }

    private RunManifest OpenManifest(RunPlan plan, string? glossary, int total)
    {
        var fingerprint = RunFingerprint.Create(plan.Project, plan.Profile, glossary);
        var existing = RunManifest.Load(plan.Paths);
        if (existing is not null && existing.Fingerprint.Diff(fingerprint) is { Count: > 0 } changed)
            throw new SettingsDriftException(changed);

        var manifest = (existing ?? new RunManifest { Fingerprint = fingerprint, Glossary = glossary, Started = time.GetLocalNow() })
            with { TotalChunks = total, Finished = null };
        manifest.Save(plan.Paths);
        return manifest;
    }

    private static void SetWarning(Dictionary<string, string> warnings, SourceChunk chunk, int responseParagraphs)
    {
        if (ParagraphCountCheck.Check(chunk.Chunk.Paragraphs.Count, responseParagraphs) is { } warning)
            warnings[chunk.Id.ToString()] = warning;
        else
            warnings.Remove(chunk.Id.ToString());
    }

    private static string Tail(string translated) =>
        string.Join("\n\n", ResponseCleaner.SplitParagraphs(translated).TakeLast(ContextParagraphs));
}
