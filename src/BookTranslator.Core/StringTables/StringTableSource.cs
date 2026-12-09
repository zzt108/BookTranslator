using BookTranslator.Core.Books;
using BookTranslator.Core.Projects;
using BookTranslator.Core.Translation;

namespace BookTranslator.Core.StringTables;

/// <summary>A project's string table: its distinct texts in batches, each batch one chunk.</summary>
public sealed class StringTableSource : ITranslationSource
{
    private readonly IStringTableFormat _format;
    private readonly StringTableDocument _document;
    private readonly IReadOnlyList<StringBatch> _batches;

    private readonly ProjectPaths _paths;

    // each walks the whole table, so it is counted once, and only when asked for
    private readonly Lazy<int> _distinctTexts;
    private readonly Lazy<int> _copiedUnchanged;
    private readonly Lazy<int> _words;

    private StringTableSource(IStringTableFormat format, StringTableDocument document,
                              IReadOnlyList<StringBatch> batches, string title, ProjectPaths paths)
    {
        _paths = paths;
        _format = format;
        _document = document;
        _batches = batches;
        Title = title;
        _distinctTexts = new(() => document.Units.Select(u => u.Text).Distinct(StringComparer.Ordinal).Count());
        _copiedUnchanged = new(() => document.Units.Count(u => !TokenCheck.HasLetter(format.Tokens, u.Text)));
        _words = new(() => document.Units.Sum(u => TokenCheck.CountWords(format.Tokens, u.Text)));
        Chunks = batches
            .Select((b, i) => new SourceChunk(new ChunkId(1, i + 1), NumberedLines.Format(b.Texts), b.Words, b.IsOversized))
            .ToList();
        LayoutHash = StringBatcher.Hash(batches);
        Translator = new BatchTranslator(format, batches);
    }

    public string Title { get; }
    public bool ProposesTitle => false;
    public IReadOnlyList<SourceChunk> Chunks { get; }
    public string? LayoutHash { get; }
    public IChunkTranslator Translator { get; }

    public string FormatName => _format.Name;
    public IReadOnlyList<StringUnit> Units => _document.Units;
    public int DistinctTexts => _distinctTexts.Value;
    public int CopiedUnchanged => _copiedUnchanged.Value;
    public int Words => _words.Value;

    public static StringTableSource Load(TranslationProject project, ProjectPaths paths)
    {
        var path = paths.Source(project.SourceFile);
        var format = StringTableFormats.Detect(path);
        var document = format.Read(path);
        return new StringTableSource(format, document,
            StringBatcher.Plan(document.Units, format.Tokens, project.ChunkWords),
            Path.GetFileNameWithoutExtension(project.SourceFile), paths);
    }

    /// <summary>
    /// The numbered lines must be intact. A token difference is saved with a warning: the user decided so on purpose.
    /// </summary>
    public ChunkCheck CheckEdit(SourceChunk chunk, string text)
    {
        TranslationSources.EnsureSameLayout(this, _paths);
        var texts = _batches[chunk.Id.Index - 1].Texts;
        IReadOnlyList<string> lines;
        try { lines = NumberedLines.Parse(text, texts.Count); }
        catch (Exception ex) when (ex is NumberedLinesException or EmptyResponseException)
        {
            throw new InvalidOperationException($"Not saved, the numbered lines are broken: {ex.Message}");
        }

        var warnings = new List<string>();
        for (int i = 0; i < texts.Count; i++)
        {
            var (failure, warning) = TokenCheck.Check(_format.Tokens, texts[i], lines[i]);
            var found = string.Join(", ", new[] { failure, warning }.OfType<string>());
            if (found.Length > 0) warnings.Add($"line {i + 1}: {found}");
        }
        return new ChunkCheck(NumberedLines.Format(lines), warnings.Count > 0 ? string.Join("; ", warnings) : null);
    }

    public bool HasOutput(ProjectPaths paths) => Outputs(paths.Output).Any();

    /// <summary>Always the whole table: what is not translated keeps its source text.</summary>
    public OutputFiles? WriteOutput(TranslationProject project, ProjectPaths paths, ChunkStore store)
    {
        TranslationSources.EnsureSameLayout(this, paths);
        var translations = Translations(store);
        var (name, pathNote) = OutputName.ForStringTable(project.SourceFile, project.From, project.To, paths.Output);
        var path = Path.Combine(paths.Output, name);
        _format.Write(path, _document, unit =>
            translations.TryGetValue(unit.Text, out var translated) ? WithEdgesOf(unit.Text, translated) : unit.Text);
        return new OutputFiles([path], DeleteOthers(paths.Output, path), pathNote);
    }

    /// <summary>Source text to translation. A batch that is missing or unreadable adds nothing.</summary>
    private Dictionary<string, string> Translations(ChunkStore store)
    {
        var translations = new Dictionary<string, string>(StringComparer.Ordinal);
        for (int k = 0; k < _batches.Count; k++)
        {
            var id = Chunks[k].Id;
            if (!store.Exists(id)) continue;
            var texts = _batches[k].Texts;
            try
            {
                var lines = NumberedLines.Parse(store.Read(id), texts.Count);
                for (int i = 0; i < texts.Count; i++) translations[texts[i]] = lines[i];
            }
            catch (Exception ex) when (ex is NumberedLinesException or EmptyResponseException)
            {
                // edited outside the app: its strings keep their source text
            }
        }
        return translations;
    }

    private static string WithEdgesOf(string source, string translated) =>
        source[..(source.Length - source.TrimStart().Length)] + translated + source[source.TrimEnd().Length..];

    private static IEnumerable<string> Outputs(string folder) =>
        Directory.Exists(folder)
            ? Directory.EnumerateFiles(folder)
                .Where(f => Path.GetExtension(f).Equals(".xml", StringComparison.OrdinalIgnoreCase))
            : [];

    private static IReadOnlyList<string> DeleteOthers(string folder, string keep)
    {
        var notDeleted = new List<string>();
        var kept = Path.GetFullPath(keep);
        foreach (var file in Outputs(folder).ToList())
        {
            if (Path.GetFullPath(file).Equals(kept, StringComparison.OrdinalIgnoreCase)) continue;
            try { File.Delete(file); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                notDeleted.Add(Path.GetFileName(file));
            }
        }
        return notDeleted;
    }

    /// <summary>
    /// A bad answer is asked again; a batch that stays bad is asked string by string; a string that still fails keeps
    /// its source text. Only a failure to reach the model leaves this class.
    /// </summary>
    private sealed class BatchTranslator(IStringTableFormat format, IReadOnlyList<StringBatch> batches) : IChunkTranslator
    {
        private const string StructuralFailure = "structural tokens differ";

        public async Task<ChunkTranslation> TranslateAsync(ChunkJob job, CancellationToken ct)
        {
            var texts = batches[job.Chunk.Id.Index - 1].Texts;
            var translated = new string?[texts.Count];
            var failures = new string?[texts.Count];
            var usage = new Usage();

            var alone = Enumerable.Range(0, texts.Count).ToList();
            try
            {
                var (lines, mismatched) = await AskAsync(job, texts, usage, ct);
                foreach (var i in alone.Except(mismatched)) translated[i] = lines[i];
                alone = mismatched;
                if (texts.Count == 1 && alone.Count > 0) failures[0] = StructuralFailure;
            }
            catch (Exception ex) when (IsBadAnswer(ex))
            {
                if (texts.Count == 1) failures[0] = ex.Message;
            }

            if (texts.Count > 1)
                foreach (var i in alone)
                {
                    try
                    {
                        var (lines, mismatched) = await AskAsync(job, [texts[i]], usage, ct);
                        if (mismatched.Count == 0) translated[i] = lines[0];
                        else failures[i] = StructuralFailure;
                    }
                    catch (Exception ex) when (IsBadAnswer(ex))
                    {
                        failures[i] = ex.Message;
                    }
                }

            var warnings = new List<string>();
            for (int i = 0; i < texts.Count; i++)
            {
                var warning = translated[i] is { } line
                    ? TokenCheck.Check(format.Tokens, texts[i], line).Warning
                    : $"source text kept ({failures[i]})";
                if (warning is not null) warnings.Add($"line {i + 1}: {warning}");
            }

            return new ChunkTranslation(
                NumberedLines.Format(texts.Select((text, i) => translated[i] ?? text.Trim()).ToList()),
                warnings.Count > 0 ? string.Join("; ", warnings) : null,
                usage.Tokens, usage.Speed, usage.Requests);
        }

        private static bool IsBadAnswer(Exception ex) =>
            ex is NumberedLinesException or EmptyResponseException or ResponseCutOffException;

        /// <summary>
        /// One series of attempts. A structural mismatch is a failed attempt too; after the last one the answer is
        /// returned with the indices of the lines that still differ.
        /// </summary>
        private async Task<(IReadOnlyList<string> Lines, List<int> Mismatched)> AskAsync(
            ChunkJob job, IReadOnlyList<string> texts, Usage usage, CancellationToken ct)
        {
            var messages = StringTablePrompt.Build(job.From, job.To, format.PromptNotes, job.Glossary,
                NumberedLines.Format(texts));
            int attempt = 0;
            return await job.Retry.ExecuteAsync(async token =>
            {
                attempt++;
                usage.Requests++;
                var result = await job.Llm.ChatAsync(messages, job.Profile.Request, token);
                usage.Add(result);
                var lines = NumberedLines.Parse(result.Text, texts.Count);
                var mismatched = Enumerable.Range(0, texts.Count)
                    .Where(i => TokenCheck.Check(format.Tokens, texts[i], lines[i]).Failure is not null)
                    .ToList();
                if (mismatched.Count > 0 && attempt < RetryPolicy.Attempts)
                    throw new NumberedLinesException(StructuralFailure);
                return (lines, mismatched);
            }, (_, _) => job.OnRetry(), ct);
        }

        private sealed class Usage
        {
            private double _speed;
            private int _measured;

            public int Requests { get; set; }
            public int Tokens { get; private set; }
            public double? Speed => _measured > 0 ? _speed / _measured : null;

            public void Add(LlmResult result)
            {
                Tokens += result.CompletionTokens;
                if (result.TokensPerSecond is not double speed) return;
                _speed += speed;
                _measured++;
            }
        }
    }
}
