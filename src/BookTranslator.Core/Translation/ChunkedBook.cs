using BookTranslator.Core.Books;
using BookTranslator.Core.Projects;

namespace BookTranslator.Core.Translation;

/// <summary>A project's book, cut into chunks in reading order.</summary>
public sealed class BookSource : ITranslationSource
{
    private BookSource(Book book, IReadOnlyList<SourceChunk> chunks, Dictionary<ChunkId, int> paragraphCounts)
    {
        Book = book;
        Chunks = chunks;
        Translator = new BookTranslator(paragraphCounts);
    }

    public Book Book { get; }
    public string Title => Book.Title;
    public bool ProposesTitle => true;
    public IReadOnlyList<SourceChunk> Chunks { get; }
    public string? LayoutHash => null;
    public IChunkTranslator Translator { get; }

    public static BookSource Load(TranslationProject project, ProjectPaths paths)
    {
        var book = BookReader.Read(paths.Source(project.SourceFile), project.PdfPagesPerChapter);
        var rules = TextRules.For(project.From);
        var chunks = new List<SourceChunk>();
        var paragraphCounts = new Dictionary<ChunkId, int>();
        foreach (var (chapter, c) in book.Chapters.Select((chapter, c) => (chapter, c)))
        foreach (var (chunk, i) in Chunker.Split(chapter.Paragraphs, project.ChunkWords, rules).Select((chunk, i) => (chunk, i)))
        {
            var id = new ChunkId(c + 1, i + 1);
            var text = string.Join("\n\n", chunk.Paragraphs);
            chunks.Add(new SourceChunk(id, text, rules.CountWords(text), chunk.IsOversized));
            paragraphCounts[id] = chunk.Paragraphs.Count;
        }
        return new BookSource(book, chunks, paragraphCounts);
    }

    public ChunkCheck CheckEdit(SourceChunk chunk, string text)
    {
        var paragraphs = ResponseCleaner.SplitParagraphs(text);
        if (paragraphs.Count == 0) throw new InvalidOperationException("The translation is empty.");
        return new ChunkCheck(string.Join("\n\n", paragraphs),
            ParagraphCountCheck.Check(ResponseCleaner.SplitParagraphs(chunk.Text).Count, paragraphs.Count));
    }

    public bool HasOutput(ProjectPaths paths) => OutputBuilder.HasOutput(paths);

    public OutputFiles? WriteOutput(TranslationProject project, ProjectPaths paths, ChunkStore store) =>
        OutputBuilder.Write(this, project, paths, store);

    private sealed class BookTranslator(Dictionary<ChunkId, int> paragraphCounts) : IChunkTranslator
    {
        private const int ContextParagraphs = 2;

        public async Task<ChunkTranslation> TranslateAsync(ChunkJob job, CancellationToken ct)
        {
            var messages = PromptStrategies.For(job.Profile.Request.Prompt).Build(new TranslationRequest(
                job.Chunk.Text, job.Previous is null ? null : Tail(job.Previous), job.From, job.To, job.Glossary));
            var limit = OutputLimit.For(job.Chunk.Text, job.Profile.Request);
            int requests = 0;
            var (paragraphs, result) = await job.Retry.ExecuteAsync(async token =>
            {
                requests++;
                var answer = await job.Llm.ChatAsync(messages, job.Profile.Request, limit, token);
                return (ResponseCleaner.Clean(answer.Text), answer);
            }, job.OnRetry, ct);
            return new ChunkTranslation(string.Join("\n\n", paragraphs),
                ParagraphCountCheck.Check(paragraphCounts[job.Chunk.Id], paragraphs.Count),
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
        var chapters = book.Chunks
            .Where(c => store.Exists(c.Id))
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
        EpubWriter.Write(epub, title, code, authors, chapters);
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
