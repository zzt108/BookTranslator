using System.Collections.Concurrent;
using BookTranslator.Core;
using BookTranslator.Core.Books;
using BookTranslator.Core.Engine;
using BookTranslator.Core.Projects;
using BookTranslator.Core.StringTables;
using BookTranslator.Core.Translation;

namespace BookTranslator.App.Services;

public enum SourceKind { Book, StringTable }

/// <summary>The last four are for a string table only.</summary>
public sealed record SourceInfo(string Title, int Chapters, int Words, int Chunks, int Oversized, string Preview,
                                IReadOnlyList<string> Authors, SourceKind Kind = SourceKind.Book,
                                string? FormatName = null, int Strings = 0, int DistinctTexts = 0,
                                int CopiedUnchanged = 0);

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
    private const int PreviewStrings = 50;

    private readonly ProjectMetadata _metadata = new(store);

    /// <summary>One per project: output writes outside a job must not meet each other's half-written files.</summary>
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _outputLocks = new();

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
    public async Task DeleteAsync(string slug)
    {
        EnsureIdle(slug);
        await Task.Run(() => store.Delete(slug));
        jobs.Forget(slug);
    }

    public void Save(TranslationProject project)
    {
        EnsureIdle(project.Slug);
        if (project.ChunkWords < 50) throw new InvalidOperationException("A chunk needs at least 50 words.");
        if (project.PdfPagesPerChapter < 1) throw new InvalidOperationException("A chapter needs at least 1 page.");
        store.SaveSettings(project);
    }

    /// <summary>The three changes of the supporting sources; refused while a job runs, which uses its own list.</summary>
    public Task<TranslationProject> AddSupportingAsync(
        string slug, string fileName, string language, Stream content, CancellationToken ct)
    {
        EnsureIdle(slug);
        return store.AddSupportingAsync(slug, fileName, language, content, ct);
    }

    public void RemoveSupporting(string slug, string sha256)
    {
        EnsureIdle(slug);
        store.RemoveSupporting(slug, sha256);
    }

    public void MoveSupporting(string slug, string sha256, bool up)
    {
        EnsureIdle(slug);
        store.MoveSupporting(slug, sha256, up);
    }

    /// <summary>Statistics of the source; for a book also writes <c>source.md</c> for checking the extraction.</summary>
    public Task<SourceInfo> AnalyzeAsync(TranslationProject project) => Task.Run(() =>
    {
        var paths = Paths(project.Slug);
        var source = TranslationSources.Load(project, paths);
        if (source is StringTableSource table) return Analyze(table);
        var book = (BookSource)source;
        var rules = TextRules.For(project.From);
        var markdown = MarkdownWriter.ToMarkdown(book.Book.Title, book.Book.Chapters);
        AtomicFile.WriteAllText(paths.SourceMarkdown, markdown);
        return new SourceInfo(
            book.Book.Title,
            book.Book.Chapters.Count,
            book.Book.Chapters.Sum(c => c.Paragraphs.Sum(rules.CountWords)),
            book.Chunks.Count,
            book.Chunks.Count(c => c.IsOversized),
            markdown.Length > PreviewLength ? markdown[..PreviewLength] + "\n\n[...]" : markdown,
            SourceAuthors.Usable(book.Book.Authors));
    });

    private static SourceInfo Analyze(StringTableSource table) => new(
        table.Title, 0, table.Words, table.Chunks.Count, table.Chunks.Count(c => c.IsOversized),
        string.Join('\n', table.Units.Take(PreviewStrings).Select(u => $"{u.Id}: {u.Text}")),
        [], SourceKind.StringTable, table.FormatName, table.Units.Count, table.DistinctTexts, table.CopiedUnchanged);

    public string ReadGlossary(string slug)
    {
        var path = Paths(slug).Glossary;
        return File.Exists(path) ? AtomicFile.ReadAllText(path) : "";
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
        var source = TranslationSources.Load(project, paths);
        TranslationSources.EnsureSameLayout(source, paths);
        return (IReadOnlyList<ReviewItem>)source.Chunks
            .Select(c => new ReviewItem(c.Id, c.Text,
                chunks.Exists(c.Id) ? chunks.Read(c.Id) : null,
                warnings.GetValueOrDefault(c.Id.ToString()),
                c.IsOversized))
            .ToList();
    });

    /// <summary>The suspect lines and the lines translated via a supporting source, from one load of the source.</summary>
    public Task<CheckedLines> CheckLinesAsync(TranslationProject project) => Task.Run(() =>
    {
        var paths = Paths(project.Slug);
        var source = TranslationSources.Load(project, paths) as ILineRepairer
                     ?? throw new InvalidOperationException("Only a string table can be checked line by line.");
        var store = new ChunkStore(paths.Chunks);
        var warnings = RunManifest.Load(paths)?.Warnings ?? [];
        return new CheckedLines(source.FindSuspects(store, warnings), source.FindTranslatedVia(store, warnings));
    });

    /// <summary>Keeps a suspect line as it is translated. No job writes the file, so this works while one runs.</summary>
    public void Accept(string slug, SuspectLine line) =>
        AcceptedLines.Accept(Paths(slug), line.Source, line.Translation);

    public void Undo(string slug, SuspectLine line) => AcceptedLines.Undo(Paths(slug), line.Source);

    /// <summary>Saves one listed line as the user edited it; refused while a job runs, as a chunk's Save is.</summary>
    public Task<ChunkCheck> SaveLineAsync(string slug, ChunkId chunk, int line, string text)
    {
        EnsureIdle(slug);
        return Task.Run(() =>
        {
            var paths = Paths(slug);
            var project = store.Load(slug) ?? throw new InvalidOperationException($"Project not found: {slug}");
            return TranslationSources.SaveLine(TranslationSources.Load(project, paths), paths, chunk, line, text);
        });
    }

    /// <summary>Saves an edited translation and checks it again, as the kind of the source says.</summary>
    public ReviewItem SaveTranslation(string slug, ReviewItem item, string text)
    {
        EnsureIdle(slug);
        var paths = Paths(slug);
        var project = store.Load(slug) ?? throw new InvalidOperationException($"Project not found: {slug}");
        var (saved, warning) = TranslationSources.SaveEdit(
            TranslationSources.Load(project, paths), paths, item.Id, text);
        return item with { Translation = saved, Warning = warning };
    }

    public Task<TrialView> TrialsAsync(TranslationProject project, int count) => Task.Run(() =>
    {
        var paths = Paths(project.Slug);
        var source = TranslationSources.Load(project, paths).Chunks.Take(count).ToList();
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

    /// <summary>Saves only the translated title; an existing output is written again.</summary>
    public Task<MetadataSaved> SaveTitleAsync(string slug, string? translatedTitle) =>
        SaveMetadataAsync(slug, () => _metadata.SaveTitle(slug, translatedTitle));

    /// <summary>Saves only the authors; an existing output is written again.</summary>
    public Task<MetadataSaved> SaveAuthorsAsync(string slug, IReadOnlyList<string>? authors) =>
        SaveMetadataAsync(slug, () => _metadata.SaveAuthors(slug, authors));

    private async Task<MetadataSaved> SaveMetadataAsync(string slug, Func<MetadataSaved> save)
    {
        EnsureIdle(slug);
        return await WithOutputLockAsync(slug, () =>
        {
            var saved = save();
            LogNotes(slug, saved.Output);
            return saved;
        });
    }

    public async Task<OutputFiles?> RebuildOutputAsync(TranslationProject project)
    {
        EnsureIdle(project.Slug);
        return await WithOutputLockAsync(project.Slug, () =>
        {
            var paths = Paths(project.Slug);
            // The stored project: a metadata save may have finished after the page took its snapshot.
            var current = store.Load(project.Slug) ?? project;
            var output = TranslationSources.Load(current, paths)
                .WriteOutput(current, paths, new ChunkStore(paths.Chunks));
            LogNotes(project.Slug, output);
            return output;
        });
    }

    private async Task<T> WithOutputLockAsync<T>(string slug, Func<T> write)
    {
        var gate = _outputLocks.GetOrAdd(slug, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync();
        try
        {
            return await Task.Run(write);
        }
        finally
        {
            gate.Release();
        }
    }

    private void LogNotes(string slug, OutputFiles? output)
    {
        if (output is { NotDeleted.Count: > 0 })
            logger.LogWarning("{Project}: old output files could not be deleted and stay for the next rebuild: {Files}",
                slug, string.Join(", ", output.NotDeleted));
        if (output?.PathNote is { } pathNote)
            logger.LogWarning("{Project}: {Note}", slug, pathNote);
    }

    public IReadOnlyList<FileInfo> OutputFiles(string slug)
    {
        var folder = new DirectoryInfo(Paths(slug).Output);
        return folder.Exists
            ? folder.GetFiles().Where(f => f.Extension is ".epub" or ".md" or ".xml").OrderBy(f => f.Name).ToList()
            : [];
    }

    private void EnsureIdle(string slug)
    {
        if (jobs.IsBusyWith(slug)) throw new InvalidOperationException("A job is running for this project.");
    }
}

/// <summary>What the Review tab lists for a string table.</summary>
public sealed record CheckedLines(IReadOnlyList<SuspectLine> Suspects, IReadOnlyList<TranslatedViaLine> TranslatedVia);
