using BookTranslator.Core;
using BookTranslator.Core.Books;
using BookTranslator.Core.Engine;
using BookTranslator.Core.Projects;
using BookTranslator.Core.Translation;

namespace BookTranslator.App.Services;

public sealed record SourceInfo(string Title, int Chapters, int Words, int Chunks, int Oversized, string Preview);

public sealed record ReviewItem(ChunkId Id, string Source, string? Translation, string? Warning, bool Oversized);

public sealed record TrialColumn(ModelProfile Profile, IReadOnlyDictionary<ChunkId, string> Chunks);

public sealed record TrialView(IReadOnlyList<SourceChunk> Source, IReadOnlyList<TrialColumn> Columns);

public abstract record UploadResult;

public sealed record Created(TranslationProject Project) : UploadResult;

/// <summary>The book is already in <paramref name="Existing"/>; it waits in the temporary place for a decision.</summary>
public sealed record Duplicate(ReceivedBook Book, IReadOnlyList<TranslationProject> Existing) : UploadResult;

/// <summary>What the project pages show and change. Reading a book takes a while, so it is done off the circuit.</summary>
public sealed class ProjectService(IProjectStore store, IProfileStore profiles, JobService jobs,
                                   ILogger<ProjectService> logger)
{
    private const int PreviewLength = 20_000;

    public IReadOnlyList<TranslationProject> List() => store.List();

    public TranslationProject? Get(string slug) => store.Load(slug);

    public ProjectPaths Paths(string slug) => store.PathsFor(slug);

    public Task<TranslationProject> CreateAsync(string fileName, Stream content, CancellationToken ct) =>
        store.CreateAsync(fileName, content, ct);

    /// <summary>
    /// Receives the book and makes a project of it, unless a project already holds the same content. The check can
    /// read large old sources (backfill), so it runs off the circuit.
    /// </summary>
    public async Task<UploadResult> UploadAsync(string fileName, Stream content, CancellationToken ct)
    {
        var book = await store.ReceiveAsync(fileName, content, ct);
        try
        {
            var existing = await Task.Run(() => store.FindBySource(book.Sha256), ct);
            return existing.Count > 0
                ? new Duplicate(book, existing)
                : new Created(store.CreateFrom(book));
        }
        catch
        {
            store.Discard(book);
            throw;
        }
    }

    public TranslationProject CreateAnyway(ReceivedBook book) => store.CreateFrom(book);

    public void Discard(ReceivedBook book) => store.Discard(book);

    /// <summary>Moves the project folder to the Recycle Bin; refused while a job runs or a file is in use.</summary>
    public Task DeleteAsync(string slug)
    {
        EnsureIdle(slug);
        return Task.Run(() => store.Delete(slug));
    }

    public void Save(TranslationProject project)
    {
        EnsureIdle(project.Slug);
        if (project.ChunkWords < 50) throw new InvalidOperationException("A chunk needs at least 50 words.");
        if (project.PdfPagesPerChapter < 1) throw new InvalidOperationException("A chapter needs at least 1 page.");
        store.Save(project);
    }

    /// <summary>Statistics of the book; also writes <c>source.md</c> for checking the extraction.</summary>
    public Task<SourceInfo> AnalyzeAsync(TranslationProject project) => Task.Run(() =>
    {
        var paths = Paths(project.Slug);
        var book = ChunkedBook.Load(project, paths);
        var markdown = MarkdownWriter.ToMarkdown(book.Book.Title, book.Book.Chapters);
        AtomicFile.WriteAllText(paths.SourceMarkdown, markdown);
        return new SourceInfo(
            book.Book.Title,
            book.Book.Chapters.Count,
            book.Book.Chapters.Sum(c => c.Paragraphs.Sum(Chunker.CountWords)),
            book.Chunks.Count,
            book.Chunks.Count(c => c.Chunk.IsOversized),
            markdown.Length > PreviewLength ? markdown[..PreviewLength] + "\n\n[...]" : markdown);
    });

    public string ReadGlossary(string slug)
    {
        var path = Paths(slug).Glossary;
        return File.Exists(path) ? File.ReadAllText(path) : "";
    }

    public void SaveGlossary(string slug, string text)
    {
        EnsureIdle(slug);
        AtomicFile.WriteAllText(Paths(slug).Glossary, text);
    }

    public Task<IReadOnlyList<ReviewItem>> ReviewAsync(TranslationProject project) => Task.Run(() =>
    {
        var paths = Paths(project.Slug);
        var chunks = new ChunkStore(paths.Chunks);
        var warnings = RunManifest.Load(paths)?.Warnings ?? [];
        return (IReadOnlyList<ReviewItem>)ChunkedBook.Load(project, paths).Chunks
            .Select(c => new ReviewItem(c.Id, c.Text,
                chunks.Exists(c.Id) ? chunks.Read(c.Id) : null,
                warnings.GetValueOrDefault(c.Id.ToString()),
                c.Chunk.IsOversized))
            .ToList();
    });

    /// <summary>Saves an edited translation and checks its paragraph count again.</summary>
    public ReviewItem SaveTranslation(string slug, ReviewItem item, string text)
    {
        EnsureIdle(slug);
        var paths = Paths(slug);
        var paragraphs = ResponseCleaner.SplitParagraphs(text);
        if (paragraphs.Count == 0) throw new InvalidOperationException("The translation is empty.");
        var saved = string.Join("\n\n", paragraphs);
        new ChunkStore(paths.Chunks).Write(item.Id, saved);

        var warning = ParagraphCountCheck.Check(ResponseCleaner.SplitParagraphs(item.Source).Count, paragraphs.Count);
        if (RunManifest.Load(paths) is { } run)
        {
            if (warning is null) run.Warnings.Remove(item.Id.ToString());
            else run.Warnings[item.Id.ToString()] = warning;
            run.Save(paths);
        }
        return item with { Translation = saved, Warning = warning };
    }

    public Task<TrialView> TrialsAsync(TranslationProject project, int count) => Task.Run(() =>
    {
        var paths = Paths(project.Slug);
        var source = ChunkedBook.Load(project, paths).Chunks.Take(count).ToList();
        var columns = profiles.All()
            .Where(p => Directory.Exists(paths.Trial(p.Id)))
            .Select(p =>
            {
                var chunks = new ChunkStore(paths.Trial(p.Id));
                return new TrialColumn(p,
                    source.Where(c => chunks.Exists(c.Id)).ToDictionary(c => c.Id, c => chunks.Read(c.Id)));
            })
            .Where(column => column.Chunks.Count > 0)
            .ToList();
        return new TrialView(source, columns);
    });

    public Task<OutputFiles?> RebuildOutputAsync(TranslationProject project)
    {
        EnsureIdle(project.Slug);
        return Task.Run(() =>
        {
            var paths = Paths(project.Slug);
            var output = OutputBuilder.Write(ChunkedBook.Load(project, paths), project, paths);
            if (output is { NotDeleted.Count: > 0 })
                logger.LogWarning("{Project}: old output files could not be deleted and stay for the next rebuild: {Files}",
                    project.Slug, string.Join(", ", output.NotDeleted));
            if (output?.PathNote is { } pathNote)
                logger.LogWarning("{Project}: {Note}", project.Slug, pathNote);
            return output;
        });
    }

    public IReadOnlyList<FileInfo> OutputFiles(string slug)
    {
        var folder = new DirectoryInfo(Paths(slug).Output);
        return folder.Exists
            ? folder.GetFiles().Where(f => f.Extension is ".epub" or ".md").OrderBy(f => f.Name).ToList()
            : [];
    }

    private void EnsureIdle(string slug)
    {
        if (jobs.IsBusyWith(slug)) throw new InvalidOperationException("A job is running for this project.");
    }
}
