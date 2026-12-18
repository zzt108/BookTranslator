using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using BookTranslator.Core.Books;
using BookTranslator.Core.Projects;

namespace BookTranslator.Core.Translation;

/// <summary>
/// A project's book, cut into chunks in reading order. The table of contents labels that are not their target
/// paragraph form one more chapter after the last, translated like any other and never written into the body.
/// </summary>
public sealed partial class BookSource : ITranslationSource
{
    private readonly ProjectPaths _paths;

    private BookSource(Book book, ProjectPaths paths, IReadOnlyList<SourceChunk> chunks,
        Dictionary<ChunkId, IReadOnlyList<int?>> paragraphSources, IReadOnlyList<TocEntry> labelled, int? readerVersion)
    {
        ReaderVersion = readerVersion;
        _paths = paths;
        Book = book;
        Chunks = chunks;
        ParagraphSources = paragraphSources;
        LabelEntries = labelled;
        LayoutHash = Hash(chunks);
        Translator = new BookTranslator(paragraphSources);
    }

    public Book Book { get; }
    public string Title => Book.Title;
    public string? ReadNote => Book.ReadNote;
    public bool ProposesTitle => true;
    public IReadOnlyList<SourceChunk> Chunks { get; }
    public string? LayoutHash { get; }
    public int? ReaderVersion { get; }
    public IChunkTranslator Translator { get; }

    /// <summary>Per chunk: the source paragraph index of each of its paragraphs (see <see cref="Chunk.Sources"/>).</summary>
    internal IReadOnlyDictionary<ChunkId, IReadOnlyList<int?>> ParagraphSources { get; }

    /// <summary>The number of the extra chapter of labels; no chunk has it when every label matches.</summary>
    internal int LabelChapter => Book.Chapters.Count + 1;

    /// <summary>The entries whose labels are translated on their own, in the order of the label chapter.</summary>
    internal IReadOnlyList<TocEntry> LabelEntries { get; }

    public static BookSource Load(TranslationProject project, ProjectPaths paths)
    {
        var rules = TextRules.For(project.From);
        var book = BookReader.Read(paths.Source(project.SourceFile), project.PdfPagesPerChapter, rules);
        var chunks = new List<SourceChunk>();
        var paragraphSources = new Dictionary<ChunkId, IReadOnlyList<int?>>();

        var labelled = (book.Toc ?? [])
            .Where(e => !IsTargetText(e.Label, book.Chapters[e.Chapter].Paragraphs[e.Paragraph]))
            .ToList();
        var chapters = book.Chapters.Select(c => (IReadOnlyList<string>)c.Paragraphs).ToList();
        if (labelled.Count > 0) chapters.Add(labelled.Select(e => e.Label).ToList());

        foreach (var (paragraphs, c) in chapters.Select((paragraphs, c) => (paragraphs, c)))
        foreach (var (chunk, i) in Chunker.Split(paragraphs, project.ChunkWords, rules).Select((chunk, i) => (chunk, i)))
        {
            var id = new ChunkId(c + 1, i + 1);
            var text = string.Join("\n\n", chunk.Paragraphs);
            chunks.Add(new SourceChunk(id, text, rules.CountWords(text), chunk.IsOversized));
            paragraphSources[id] = chunk.Sources;
        }
        return new BookSource(book, paths, chunks, paragraphSources, labelled,
            PdfBookReader.PdfReaderVersionFor(project.SourceFile));
    }

    /// <summary>
    /// Whether a label says what its target paragraph says, so the paragraph's translation can serve as the label.
    /// Footnote marks and white space do not count; a label cut with an ellipsis matches the paragraph it begins.
    /// </summary>
    internal static bool IsTargetText(string label, string paragraph)
    {
        var wanted = Plain(label);
        var text = Plain(paragraph);
        if (wanted == text) return true;
        var rest = CutEnd().Replace(wanted, "").TrimEnd();
        return rest.Length > 0 && rest != wanted && text.StartsWith(rest, StringComparison.Ordinal);
    }

    private static string Plain(string text) => Whitespace().Replace(FootnoteMarks.Remove(text), " ").Trim();

    /// <summary>Every chunk's id and text: a reader or chunker that moves text changes it.</summary>
    private static string Hash(IReadOnlyList<SourceChunk> chunks)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var chunk in chunks)
            hash.AppendData(Encoding.UTF8.GetBytes($"{chunk.Id}\0{chunk.Text}\0"));
        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }

    [GeneratedRegex(@"(…|\.\.\.)\z")]
    private static partial Regex CutEnd();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    public ChunkCheck CheckEdit(SourceChunk chunk, string text)
    {
        TranslationSources.EnsureSameLayout(this, _paths);
        var paragraphs = ResponseCleaner.SplitParagraphs(text);
        if (paragraphs.Count == 0) throw new InvalidOperationException("The translation is empty.");
        var edited = string.Join("\n\n", paragraphs);
        return new ChunkCheck(edited, FootnoteMarkCheck.Join(
            ParagraphCountCheck.Check(ResponseCleaner.SplitParagraphs(chunk.Text).Count, paragraphs.Count),
            FootnoteMarkCheck.Check(chunk.Text, edited)));
    }

    public bool HasOutput(ProjectPaths paths) => OutputBuilder.HasOutput(paths);

    public OutputFiles? WriteOutput(TranslationProject project, ProjectPaths paths, ChunkStore store) =>
        OutputBuilder.Write(this, project, paths, store);

    private sealed class BookTranslator(IReadOnlyDictionary<ChunkId, IReadOnlyList<int?>> paragraphs) : IChunkTranslator
    {
        private const int ContextParagraphs = 2;

        public async Task<ChunkTranslation> TranslateAsync(ChunkJob job, CancellationToken ct)
        {
            var strategy = PromptStrategies.For(job.Profile.Request.Prompt);
            IReadOnlyList<ChatMessage> Messages(string? previous) => strategy.Build(
                new TranslationRequest(job.Chunk.Text, previous, job.From, job.To, job.Glossary));
            var messages = Messages(job.Previous is null ? null : Tail(job.Previous));
            var limit = OutputLimit.For(job.Chunk.Text, job.Profile.Request);
            int requests = 0;
            var (answered, result) = await job.Retry.ExecuteAsync(async token =>
            {
                requests++;
                try
                {
                    var answer = await job.Llm.ChatAsync(messages, job.Profile.Request, limit, token);
                    return (ResponseCleaner.Clean(answer.Text), answer);
                }
                catch (BadAnswerException)
                {
                    // the model can loop on the previous passage, so a bad answer is asked again without it
                    messages = Messages(null);
                    throw;
                }
            }, job.OnRetry, ct);
            var translated = string.Join("\n\n", answered);
            var warning = FootnoteMarkCheck.Join(
                ParagraphCountCheck.Check(paragraphs[job.Chunk.Id].Count, answered.Count),
                FootnoteMarkCheck.Check(job.Chunk.Text, translated));
            return new ChunkTranslation(translated, warning,
                result.CompletionTokens, result.TokensPerSecond, requests);
        }

        private static string Tail(string translated) =>
            string.Join("\n\n", ResponseCleaner.SplitParagraphs(translated).TakeLast(ContextParagraphs));
    }
}

internal static class OutputBuilder
{
    /// <summary>Writes EPUB and Markdown from the chunks present; null when there is none.</summary>
    public static OutputFiles? Write(BookSource book, TranslationProject project, ProjectPaths paths, ChunkStore store)
    {
        TranslationSources.EnsureSameLayout(book, paths);
        var chapters = book.Chunks
            .Where(c => c.Id.Chapter < book.LabelChapter && store.Exists(c.Id))
            .GroupBy(c => c.Id.Chapter)
            .Select(g => new Chapter(g.SelectMany(c => ResponseCleaner.SplitParagraphs(store.Read(c.Id))).ToList()))
            .ToList();
        if (chapters.Count == 0) return null;

        var code = LanguageCodes.For(project.To);
        var title = string.IsNullOrWhiteSpace(project.TranslatedTitle) ? book.Book.Title : project.TranslatedTitle.Trim();
        var stem = OutputName.Stem(code, project.TranslatedTitle, book.Book.Title,
            Path.GetFileNameWithoutExtension(project.SourceFile), OutputName.MaxLengthFor(paths.Output));
        var epub = paths.OutputFile(stem, "epub");
        var markdown = paths.OutputFile(stem, "md");
        Directory.CreateDirectory(paths.Output);
        AtomicFile.WriteAllText(markdown, MarkdownWriter.ToMarkdown(title, chapters));
        var authors = project.Authors ?? SourceAuthors.Usable(book.Book.Authors);
        EpubWriter.Write(epub, title, code, authors, chapters, OutputToc.Resolve(book, store));
        return new OutputFiles([epub, markdown], DeleteOthers(paths.Output, [epub, markdown]), PathNoteFor(markdown));
    }

    /// <summary>True when the output folder holds an EPUB, whatever its name.</summary>
    public static bool HasOutput(ProjectPaths paths) =>
        Directory.Exists(paths.Output)
        && Directory.EnumerateFiles(paths.Output)
            .Any(f => Path.GetExtension(f).Equals(".epub", StringComparison.OrdinalIgnoreCase));

    /// <summary>Only when the floor of <see cref="OutputName.MinLength"/> was used and the path is still too long.</summary>
    private static string? PathNoteFor(string markdown)
    {
        var length = Path.GetFullPath(markdown).Length + AtomicFile.TempExtension.Length;
        return length <= OutputName.MaxFullPath
            ? null
            : $"The output folder is too long: the full path of the output is {length} characters, over {OutputName.MaxFullPath}; "
              + "programs that are not long-path aware (Calibre) may not open it. Move the projects root to a shorter folder.";
    }

    /// <summary>
    /// A new title or language gives new file names; the files of the old names would only confuse a library.
    /// Only <c>.epub</c> and <c>.md</c> files go; one that cannot be deleted is left for the next rebuild.
    /// </summary>
    private static IReadOnlyList<string> DeleteOthers(string folder, IReadOnlyList<string> keep)
    {
        var kept = keep.Select(Path.GetFullPath).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var notDeleted = new List<string>();
        foreach (var file in Directory.EnumerateFiles(folder))
        {
            var extension = Path.GetExtension(file);
            bool ours = extension.Equals(".epub", StringComparison.OrdinalIgnoreCase)
                        || extension.Equals(".md", StringComparison.OrdinalIgnoreCase);
            if (!ours || kept.Contains(Path.GetFullPath(file))) continue;
            try { File.Delete(file); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                notDeleted.Add(Path.GetFileName(file));
            }
        }
        return notDeleted;
    }
}
