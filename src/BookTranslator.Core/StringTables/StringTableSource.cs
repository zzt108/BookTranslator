using BookTranslator.Core.Books;
using BookTranslator.Core.Projects;
using BookTranslator.Core.Translation;

namespace BookTranslator.Core.StringTables;

/// <summary>A project's string table: its distinct texts in batches, each batch one chunk.</summary>
public sealed class StringTableSource : ITranslationSource, ILineRepairer
{
    private readonly IStringTableFormat _format;
    private readonly StringTableDocument _document;
    private readonly IReadOnlyList<StringBatch> _batches;

    private readonly ProjectPaths _paths;
    private readonly BatchTranslator _translator;
    private readonly bool _hasSupporting;

    // each walks the whole table, so it is counted once, and only when asked for
    private readonly Lazy<int> _distinctTexts;
    private readonly Lazy<int> _copiedUnchanged;
    private readonly Lazy<int> _words;
    private readonly TextRules _textRules;

    private StringTableSource(IStringTableFormat format, StringTableDocument document,
                              IReadOnlyList<StringBatch> batches, TextRules textRules, string title, ProjectPaths paths,
                              IReadOnlyList<SupportingSource> supporting)
    {
        _paths = paths;
        _format = format;
        _textRules = textRules;
        _document = document;
        _hasSupporting = supporting.Count > 0;
        _batches = batches;
        Title = title;
        _distinctTexts = new(() => document.Units.Select(u => u.Text).Distinct(StringComparer.Ordinal).Count());
        _copiedUnchanged = new(() => document.Units.Count(u => !TokenCheck.HasLetter(format.Tokens, u.Text)));
        _words = new(() => document.Units.Sum(u => TokenCheck.CountWords(format.Tokens, u.Text, textRules)));
        Chunks = batches
            .Select((b, i) => new SourceChunk(new ChunkId(1, i + 1), NumberedLines.Format(b.Texts), b.Words, b.IsOversized))
            .ToList();
        LayoutHash = StringBatcher.Hash(batches);
        // read only when a string is given up: every other load of the source needs no supporting text
        var paired = new Lazy<SupportingTexts>(() => SupportingTexts.Build(
            document, supporting.Select(s => ReadSupporting(format, paths, s)).ToList(), format.Tokens));
        _translator = new BatchTranslator(format, batches, supporting, paired);
    }

    public string Title { get; }
    public bool ProposesTitle => false;
    public IReadOnlyList<SourceChunk> Chunks { get; }
    public string? LayoutHash { get; }
    public IChunkTranslator Translator => _translator;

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
        var textRules = TextRules.For(project.From);
        return new StringTableSource(format, document,
            StringBatcher.Plan(document.Units, format.Tokens, project.ChunkWords, textRules), textRules,
            Path.GetFileNameWithoutExtension(project.SourceFile), paths, project.SupportingSources);
    }

    private static StringTableDocument ReadSupporting(
        IStringTableFormat format, ProjectPaths paths, SupportingSource source)
    {
        try { return format.Read(paths.Supporting(source)); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidStringTableException)
        {
            throw new InvalidOperationException(
                $"The supporting source {source.File} cannot be read: {ex.Message}", ex);
        }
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

        var warnings = new List<LineWarning>();
        for (int i = 0; i < texts.Count; i++)
        {
            if (TokenFindings(texts[i], lines[i]) is { } found) warnings.Add(new LineWarning(i + 1, found));
        }
        return new ChunkCheck(NumberedLines.Format(lines), LineWarnings.Format(warnings));
    }

    public ChunkCheck CheckLine(SourceChunk chunk, string stored, string? warning, int line, string text)
    {
        TranslationSources.EnsureSameLayout(this, _paths);
        if (text.AsSpan().IndexOfAny('\r', '\n') >= 0)
            throw new InvalidOperationException("Not saved, a line cannot hold a line break.");

        var texts = _batches[chunk.Id.Index - 1].Texts;
        string saved;
        try
        {
            var lines = NumberedLines.Parse(stored, texts.Count).ToList();
            lines[line - 1] = text;
            // read back, so an empty text or a character XML cannot hold is refused
            saved = NumberedLines.Format(NumberedLines.Parse(NumberedLines.Format(lines), texts.Count));
        }
        catch (Exception ex) when (ex is NumberedLinesException or EmptyResponseException)
        {
            throw new InvalidOperationException($"Not saved: {ex.Message}");
        }

        var added = TokenFindings(texts[line - 1], text.Trim()) is { } found
            ? new[] { new LineWarning(line, found) }
            : [];
        return new ChunkCheck(saved, LineWarnings.Merge(warning, [line], added));
    }

    private string? TokenFindings(string source, string translation)
    {
        var (failure, warning) = TokenCheck.Check(_format.Tokens, source, translation);
        var found = string.Join(", ", new[] { failure, warning }.OfType<string>());
        return found.Length > 0 ? found : null;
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

    public IReadOnlyList<SuspectLine> FindSuspects(ChunkStore store, IReadOnlyDictionary<string, string> warnings)
    {
        TranslationSources.EnsureSameLayout(this, _paths);
        var accepted = AcceptedLines.Load(_paths);
        return StoredBatches(store)
            .SelectMany(b => Suspects(b.Id, b.Texts, b.Lines, warnings.GetValueOrDefault(b.Id.ToString()), accepted))
            .ToList();
    }

    public IReadOnlyList<TranslatedViaLine> FindTranslatedVia(
        ChunkStore store, IReadOnlyDictionary<string, string> warnings)
    {
        TranslationSources.EnsureSameLayout(this, _paths);
        var found = new List<TranslatedViaLine>();
        foreach (var (id, texts, lines) in StoredBatches(store))
            foreach (var entry in LineWarnings.Parse(warnings.GetValueOrDefault(id.ToString()))
                         .OrderBy(e => e.Line))
            {
                if (entry.Line < 1 || entry.Line > texts.Count) continue;
                if (LineWarnings.ParseTranslatedVia(entry.Text) is not var (language, file)) continue;
                found.Add(new TranslatedViaLine(id, entry.Line, language, file, texts[entry.Line - 1], lines[entry.Line - 1]));
            }
        return found;
    }

    public Task<ChunkRepair> RepairAsync(ChunkJob job, string stored, string? warning, CancellationToken ct)
    {
        var texts = _batches[job.Chunk.Id.Index - 1].Texts;
        IReadOnlyList<string> lines;
        try { lines = NumberedLines.Parse(stored, texts.Count); }
        catch (Exception ex) when (ex is NumberedLinesException or EmptyResponseException)
        {
            return Task.FromResult(new ChunkRepair(stored, warning, 0, 0)); // broken since the check: left alone
        }
        var open = Suspects(job.Chunk.Id, texts, lines, warning, AcceptedLines.Load(_paths))
            .Where(s => s.Open)
            .ToList();
        return _translator.RepairAsync(job, texts, lines, open, warning, ct);
    }

    private IEnumerable<SuspectLine> Suspects(
        ChunkId id, IReadOnlyList<string> texts, IReadOnlyList<string> lines, string? warning, AcceptedLines accepted)
    {
        var entries = LineWarnings.Parse(warning);
        var kept = entries
            .Where(e => LineWarnings.IsSourceKept(e.Text))
            .Select(e => e.Line)
            .ToHashSet();
        // a kept supporting text stays listed after the last source is removed; a kept source text needs a helper
        var givenUp = entries
            .Where(e => LineWarnings.IsSupportingKept(e.Text)
                        || (_hasSupporting && LineWarnings.IsSourceKept(e.Text)))
            .Select(e => e.Line)
            .ToHashSet();
        var reasons = SuspectLines.Check(_format.Tokens, texts, lines, _textRules);
        for (int i = 0; i < texts.Count; i++)
        {
            var reason = givenUp.Contains(i + 1) ? SuspectLines.GivenUp : reasons[i];
            if (reason is null) continue;
            var keptBefore = reason == SuspectLines.Unchanged && kept.Contains(i + 1);
            yield return new SuspectLine(id, i + 1, reason, texts[i], lines[i], keptBefore,
                accepted.Contains(texts[i], lines[i]));
        }
    }

    /// <summary>The translated batches. A batch that is missing or unreadable is left out.</summary>
    private IEnumerable<(ChunkId Id, IReadOnlyList<string> Texts, IReadOnlyList<string> Lines)> StoredBatches(
        ChunkStore store)
    {
        for (int k = 0; k < _batches.Count; k++)
        {
            var id = Chunks[k].Id;
            if (!store.Exists(id)) continue;
            var texts = _batches[k].Texts;
            IReadOnlyList<string> lines;
            try { lines = NumberedLines.Parse(store.Read(id), texts.Count); }
            catch (Exception ex) when (ex is NumberedLinesException or EmptyResponseException)
            {
                continue; // edited outside the app: its strings keep their source text
            }
            yield return (id, texts, lines);
        }
    }

    /// <summary>Source text to translation.</summary>
    private Dictionary<string, string> Translations(ChunkStore store)
    {
        var translations = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (_, texts, lines) in StoredBatches(store))
            for (int i = 0; i < texts.Count; i++) translations[texts[i]] = lines[i];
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
    /// A batch with broken numbering is salvaged line by line where it can be, and asked again where it cannot; the
    /// strings a batch could not give (broken, cut off, with differing structural tokens or suspect) are asked one by
    /// one; a string that still fails goes to the supporting sources and else keeps its source text. Only a failure to
    /// reach the model, or a supporting source that cannot be read, leaves this class.
    /// </summary>
    private sealed class BatchTranslator(
        IStringTableFormat format, IReadOnlyList<StringBatch> batches, IReadOnlyList<SupportingSource> supporting,
        Lazy<SupportingTexts> paired) : IChunkTranslator
    {
        private const string StructuralFailure = "structural tokens differ";

        /// <summary>In the order a note names them.</summary>
        private static readonly string[] SuspectReasons =
            [SuspectLines.Unchanged, SuspectLines.SourceEchoed, SuspectLines.Repeated];

        /// <summary>One batch answer: null lines are to be asked alone, for the reason in Salvaged.</summary>
        private sealed record Answer(IReadOnlyList<string?> Lines, string? Salvaged);

        /// <summary>What a string the primary source could not give is stored as, with its warning.</summary>
        private sealed record GivenUp(string Line, string Warning, bool Translated);

        public async Task<ChunkTranslation> TranslateAsync(ChunkJob job, CancellationToken ct)
        {
            var texts = batches[job.Chunk.Id.Index - 1].Texts;
            var translated = new string?[texts.Count];
            var givenUp = new string?[texts.Count];
            var usage = new Usage();

            // A batch of one has nothing to take apart: it is asked as a single string right away.
            List<int> alone = [0];
            if (texts.Count > 1)
            {
                (alone, var reason) = await AskBatchAsync(job, texts, translated, usage, ct);
                if (alone.Count > 0) job.OnNote(AskingNote(alone.Count, reason));
            }
            foreach (var i in alone)
            {
                var (line, failure) = await AskAloneAsync(job, texts[i], texts[i], usage, ct);
                if (line is null)
                    (line, givenUp[i], _) = await GiveUpAsync(job, texts[i], failure, usage, ct);
                translated[i] = line;
            }

            var warnings = Enumerable.Range(0, texts.Count)
                .Select(i => WarningFor(i + 1, texts[i], translated[i]!, givenUp[i]))
                .OfType<LineWarning>();

            return new ChunkTranslation(
                NumberedLines.Format(translated.Select(line => line!).ToList()),
                LineWarnings.Format(warnings), usage.Tokens, usage.Speed, usage.Requests);
        }

        public async Task<ChunkRepair> RepairAsync(
            ChunkJob job, IReadOnlyList<string> texts, IReadOnlyList<string> stored,
            IReadOnlyList<SuspectLine> suspects, string? warning, CancellationToken ct)
        {
            var lines = stored.ToList();
            if (suspects.Count == 0) return new ChunkRepair(NumberedLines.Format(lines), warning, 0, 0);

            // a given-up line is not asked from the primary source again: it failed already
            var again = suspects.Count(s => s.Reason != SuspectLines.GivenUp);
            var reasons = SuspectReasons.Where(r => suspects.Any(s => s.Reason == r));
            if (again > 0) job.OnNote(AskingNote(again, string.Join("; ", reasons)));
            var entries = LineWarnings.Parse(warning);
            var added = new List<LineWarning>();
            var usage = new Usage();
            int failed = 0;
            foreach (var suspect in suspects)
            {
                int i = suspect.Line - 1;
                var (line, failure) = suspect.Reason == SuspectLines.GivenUp
                    ? (null, LineWarnings.GivenUpReason(entries.First(e => e.Line == suspect.Line).Text))
                    : await AskAloneAsync(job, texts[i], texts[i], usage, ct);
                string? givenUp = null;
                if (line is null)
                {
                    (line, givenUp, var done) = await GiveUpAsync(job, texts[i], failure, usage, ct);
                    if (!done) failed++;
                }
                lines[i] = line;
                if (WarningFor(suspect.Line, texts[i], line, givenUp) is { } found) added.Add(found);
            }
            var repaired = suspects.Select(s => s.Line).ToHashSet();
            return new ChunkRepair(NumberedLines.Format(lines), LineWarnings.Merge(warning, repaired, added),
                suspects.Count, failed);
        }

        private static string AskingNote(int count, string reason) =>
            $"asking {count} {(count == 1 ? "string" : "strings")} one by one ({reason})";

        /// <summary>A given-up line has its warning already; a translated one is checked for its format tokens.</summary>
        private LineWarning? WarningFor(int line, string source, string translation, string? givenUp)
        {
            var warning = givenUp ?? TokenCheck.Check(format.Tokens, source, translation).Warning;
            return warning is null ? null : new LineWarning(line, warning);
        }

        /// <summary>
        /// The fallback for a string the primary source could not give: its text in each supporting source is asked, in
        /// their order; without a good answer the supporting text the user reads best is kept, else the primary text.
        /// </summary>
        private async Task<GivenUp> GiveUpAsync(
            ChunkJob job, string text, string? failure, Usage usage, CancellationToken ct)
        {
            if (supporting.Count > 0)
            {
                var texts = paired.Value.For(text);
                for (int s = 0; s < supporting.Count; s++)
                {
                    if (texts[s] is not { } other) continue;
                    var source = supporting[s];
                    var name = $"{source.Language} \"{source.File}\"";
                    job.OnNote($"asking 1 string via {name}");
                    var (line, why) = await AskAloneAsync(
                        job with { From = source.Language }, other, text, usage, ct);
                    if (line is not null)
                        return new GivenUp(
                            line, LineWarnings.TranslatedVia(source, failure, FormatDiffers(text, line)), true);
                    job.OnNote($"no translation via {name} ({why})");
                }

                // the primary language does not compete: a supporting source is there because it was not enough
                var best = Enumerable.Range(0, supporting.Count)
                    .Where(s => texts[s] is not null && job.Reader.Reads(supporting[s].Language))
                    .OrderBy(s => job.Reader.Rank(supporting[s].Language)) // stable: equal ranks keep the list order
                    .Select(s => (int?)s)
                    .FirstOrDefault();
                if (best is int kept)
                {
                    var line = texts[kept]!.Trim();
                    return new GivenUp(
                        line, LineWarnings.SupportingKept(supporting[kept], failure, FormatDiffers(text, line)), false);
                }
            }
            return new GivenUp(text.Trim(), LineWarnings.SourceKept(failure), false);
        }

        /// <summary>
        /// Puts the good lines into <paramref name="translated"/> and returns the indices still to ask one by one, with
        /// the reason. A cut-off answer is not asked again: the same batch would most likely be cut off again.
        /// </summary>
        private async Task<(List<int> Alone, string Reason)> AskBatchAsync(
            ChunkJob job, IReadOnlyList<string> texts, string?[] translated, Usage usage, CancellationToken ct)
        {
            var all = Enumerable.Range(0, texts.Count).ToList();
            var ask = Request(job, texts, usage, salvage: true);
            try
            {
                var (answer, cutOff) = await job.Retry.ExecuteAsync<(Answer? Answer, string? CutOff)>(
                    async token =>
                    {
                        try { return (await ask(token), null); }
                        catch (ResponseCutOffException ex) { return (null, ex.Message); }
                    }, job.OnRetry, ct);
                if (answer is null) return (all, cutOff!);

                var mismatched = all
                    .Where(i => answer.Lines[i] is { } line && TokensDiffer(texts[i], line))
                    .ToList();
                // a mismatched line already has its reason, so it neither gets a second one nor counts as repeated
                var suspects = SuspectLines.Check(format.Tokens, texts,
                    all.Select(i => mismatched.Contains(i) ? null : answer.Lines[i]).ToList(), TextRules.For(job.From));
                var again = all
                    .Where(i => answer.Lines[i] is null || mismatched.Contains(i) || suspects[i] is not null)
                    .ToList();
                foreach (var i in all.Except(again)) translated[i] = answer.Lines[i];
                var reasons = new[] { answer.Salvaged, mismatched.Count > 0 ? StructuralFailure : null }
                    .Concat(SuspectReasons.Where(suspects.Contains));
                return (again, string.Join("; ", reasons.OfType<string>()));
            }
            catch (BadAnswerException ex) { return (all, ex.Message); }
        }

        /// <summary>
        /// One string: its translation, or why every attempt failed. The answer keeps the structural tokens of
        /// <paramref name="primary"/>, which is <paramref name="text"/> itself unless a supporting text is asked.
        /// </summary>
        private async Task<(string? Line, string? Failure)> AskAloneAsync(
            ChunkJob job, string text, string primary, Usage usage, CancellationToken ct)
        {
            var ask = Request(job, [text], usage, salvage: false);
            var rules = TextRules.For(job.From);
            try
            {
                var line = await job.Retry.ExecuteAsync(async token =>
                {
                    // never null without salvage
                    var answer = (await ask(token)).Lines[0]!;
                    if (TokensDiffer(primary, answer)) throw new NumberedLinesException(StructuralFailure);
                    return SuspectLines.Check(format.Tokens, [text], [answer], rules)[0] is { } suspect
                        ? throw new NumberedLinesException(suspect)
                        : answer;
                }, job.OnRetry, ct);
                return (line, null);
            }
            catch (BadAnswerException ex) { return (null, ex.Message); }
        }

        /// <summary>One attempt at translating <paramref name="texts"/>, as often as it is called.</summary>
        private Func<CancellationToken, Task<Answer>> Request(
            ChunkJob job, IReadOnlyList<string> texts, Usage usage, bool salvage)
        {
            var numbered = NumberedLines.Format(texts);
            var messages = StringTablePrompt.Build(job.From, job.To, format.PromptNotes, job.Glossary, numbered);
            var limit = OutputLimit.For(numbered, job.Profile.Request);
            int attempt = 0;
            return async token =>
            {
                attempt++;
                usage.Requests++;
                var result = await job.Llm.ChatAsync(messages, job.Profile.Request, limit, token);
                usage.Add(result);
                var (text, closed) = NumberedLines.CloseBentPrefixes(result.Text, texts.Count, format.Tokens.Token);
                Answer answer;
                try { answer = new Answer(NumberedLines.Parse(text, texts.Count), null); }
                catch (NumberedLinesException ex)
                {
                    var salvaged = salvage ? NumberedLines.Salvage(text, texts.Count) : null;
                    HandOver(job, new RejectedAnswer(
                        job.Chunk.Id, attempt, RetryPolicy.Attempts, salvaged?.Reason ?? ex.Message, numbered, result.Text));
                    if (salvaged is null) throw;
                    answer = new Answer(salvaged.Texts, salvaged.Reason);
                }
                if (closed > 0) job.OnNote($"closed {closed} broken {(closed == 1 ? "prefix" : "prefixes")}");
                var restored = 0;
                var lines = new string?[answer.Lines.Count];
                for (var i = 0; i < lines.Length; i++)
                {
                    if (answer.Lines[i] is not { } line) continue;
                    var (fixedLine, count) = format.RepairTokens(texts[i], line);
                    lines[i] = fixedLine;
                    restored += count;
                }
                if (restored > 0) job.OnNote($"restored {restored} broken {(restored == 1 ? "token" : "tokens")}");
                return answer with { Lines = lines };
            };
        }

        /// <summary>
        /// The hook is diagnostics only: its failure must not take the place of the refusal, which decides the retry
        /// and the fallback.
        /// </summary>
        private static void HandOver(ChunkJob job, RejectedAnswer answer)
        {
            try { job.OnRejected?.Invoke(answer); }
            catch (Exception) { }
        }

        private bool TokensDiffer(string source, string translation) =>
            TokenCheck.Check(format.Tokens, source, translation).Failure is not null;

        private bool FormatDiffers(string source, string translation) =>
            TokenCheck.Check(format.Tokens, source, translation).Warning is not null;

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
