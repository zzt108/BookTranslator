using System.Collections.Concurrent;
using BookTranslator.Core.Books;
using BookTranslator.Core.Engine;
using BookTranslator.Core.Jobs;
using BookTranslator.Core.StringTables;
using BookTranslator.Core.Translation;
using Microsoft.Extensions.Logging;

namespace BookTranslator.Core.Projects;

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
public sealed class ProjectService(IProjectStore store, IProfileStore profiles, IProjectJobs jobs,
                                   ILogger<ProjectService> logger)
{
    private const int PreviewLength = 20_000;
    private const int PreviewStrings = 50;

    private readonly ProjectMetadata _metadata = new(store);

    /// <summary>One per project: output writes outside a job must not meet each other's half-written files.</summary>
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _outputLocks = new();

    private readonly Lock _tagsLock = new();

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
        jobs.EnsureIdle(slug);
        await Task.Run(() => store.Delete(slug));
        jobs.Forget(slug);
    }

    /// <summary>
    /// Makes a new project from this one with another profile (source, settings, glossary, trials and tags, no run
    /// state). A blank title becomes "&lt;Title&gt; (&lt;profile name&gt;)". Refused while a job runs or for an unknown profile.
    /// </summary>
    public async Task<TranslationProject> CloneAsync(string slug, string profileId, string? title)
    {
        jobs.EnsureIdle(slug);
        var profile = profiles.Existing(profileId ?? "");
        var name = string.IsNullOrWhiteSpace(title) ? DefaultCloneTitle(slug, profile.Id) : title.Trim();
        return await Task.Run(() => store.CloneWithProfile(slug, profile.Id, name));
    }

    /// <summary>
    /// "&lt;Title&gt; (&lt;profile name&gt;)", with " 2", " 3"... added while a project already has that title, so a
    /// clone is never a twin of another project in the list. A title the user types is never changed.
    /// </summary>
    public string DefaultCloneTitle(string slug, string profileId)
    {
        var baseTitle = $"{store.Existing(slug).Title} ({profiles.Existing(profileId ?? "").Name})";
        var title = baseTitle;
        for (var n = 2; IsTitleTaken(title); n++) title = $"{baseTitle} {n}";
        return title;
    }

    /// <summary>Whether a project already has this title (edge whitespace and case do not count).</summary>
    public bool IsTitleTaken(string? title) =>
        store.List().Any(p => string.Equals(p.Title.Trim(), title?.Trim(), StringComparison.CurrentCultureIgnoreCase));

    public void Save(TranslationProject project)
    {
        jobs.EnsureIdle(project.Slug);
        if (project.ChunkWords < 50) throw new InvalidOperationException("A chunk needs at least 50 words.");
        if (project.PdfPagesPerChapter < 1) throw new InvalidOperationException("A chapter needs at least 1 page.");
        store.SaveSettings(project);
    }

    /// <summary>The three changes of the supporting sources; refused while a job runs, which uses its own list.</summary>
    public Task<TranslationProject> AddSupportingAsync(
        string slug, string fileName, string language, Stream content, CancellationToken ct)
    {
        jobs.EnsureIdle(slug);
        return store.AddSupportingAsync(slug, fileName, language, content, ct);
    }

    public void RemoveSupporting(string slug, string sha256)
    {
        jobs.EnsureIdle(slug);
        store.RemoveSupporting(slug, sha256);
    }

    public void MoveSupporting(string slug, string sha256, bool up)
    {
        jobs.EnsureIdle(slug);
        store.MoveSupporting(slug, sha256, up);
    }

    /// <summary>Statistics of the source; for a book also writes <c>source.md</c> for checking the extraction.</summary>
    public Task<SourceInfo> AnalyzeAsync(TranslationProject project) => Task.Run(() =>
    {
        var (paths, source) = LoadSource(project);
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

    public string ReadGlossary(string slug) => GlossaryFile.Read(Paths(slug)) ?? "";

    public void SaveGlossary(string slug, string text)
    {
        jobs.EnsureIdle(slug);
        GlossaryFile.Write(Paths(slug), text);
    }

    /// <summary>The project's tags in display order; none for an untagged project.</summary>
    public IReadOnlyList<string> Tags(string slug) => TagsFile.Read(Paths(slug));

    /// <summary>The tags of each listed project, by slug; one small file per project.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> TagsBySlug(IEnumerable<TranslationProject> projects) =>
        projects.ToDictionary(p => p.Slug, p => Tags(p.Slug));

    /// <summary>
    /// Adds a tag (refused over the length limit or for a missing project). No job reads or writes the tags, so this
    /// works while one runs.
    /// </summary>
    public IReadOnlyList<string> AddTag(string slug, string? tag)
    {
        ProjectTags.Validate(tag);
        return ChangeTags(slug, tags => ProjectTags.Add(tags, tag));
    }

    public IReadOnlyList<string> RemoveTag(string slug, string? tag) =>
        ChangeTags(slug, tags => ProjectTags.Remove(tags, tag));

    /// <summary>Load, change and save under one lock, so two quick edits (two browser tabs) never lose each other.</summary>
    private IReadOnlyList<string> ChangeTags(string slug, Func<IReadOnlyList<string>, IReadOnlyList<string>> change)
    {
        var paths = Paths(slug);
        lock (_tagsLock)
        {
            var tags = change(TagsFile.Read(paths));
            TagsFile.Write(paths, tags);
            return tags;
        }
    }

    public Task<IReadOnlyList<ReviewItem>> ReviewAsync(TranslationProject project) => Task.Run(() =>
    {
        var (paths, source) = LoadSource(project);
        var chunks = new ChunkStore(paths.Chunks);
        var warnings = RunManifest.WarningsOf(paths);
        TranslationSources.EnsureSameLayout(source, paths);
        return (IReadOnlyList<ReviewItem>)source.Chunks
            .Select(c => new ReviewItem(c.Id, c.Text,
                chunks.Exists(c.Id) ? chunks.Read(c.Id) : null,
                RunManifest.WarningOf(warnings, c.Id),
                c.IsOversized))
            .ToList();
    });

    /// <summary>The suspect lines and the lines translated via a supporting source, from one load of the source.</summary>
    public Task<CheckedLines> CheckLinesAsync(TranslationProject project) => Task.Run(() =>
    {
        var (paths, loaded) = LoadSource(project);
        var source = loaded as ILineRepairer
                     ?? throw new InvalidOperationException("Only a string table can be checked line by line.");
        var store = new ChunkStore(paths.Chunks);
        var warnings = RunManifest.WarningsOf(paths);
        return new CheckedLines(source.FindSuspects(store, warnings), source.FindTranslatedVia(store, warnings));
    });

    /// <summary>Keeps a suspect line as it is translated. No job writes the file, so this works while one runs.</summary>
    public void Accept(string slug, SuspectLine line) =>
        AcceptedLines.Accept(Paths(slug), line.Source, line.Translation);

    public void Undo(string slug, SuspectLine line) => AcceptedLines.Undo(Paths(slug), line.Source);

    /// <summary>Saves one listed line as the user edited it; refused while a job runs, as a chunk's Save is.</summary>
    public Task<ChunkCheck> SaveLineAsync(string slug, ChunkId chunk, int line, string text)
    {
        jobs.EnsureIdle(slug);
        return Task.Run(() =>
        {
            var (paths, source) = LoadSource(slug);
            return TranslationSources.SaveLine(source, paths, chunk, line, text);
        });
    }

    /// <summary>Saves an edited translation and checks it again, as the kind of the source says.</summary>
    public ReviewItem SaveTranslation(string slug, ReviewItem item, string text)
    {
        jobs.EnsureIdle(slug);
        var (paths, source) = LoadSource(slug);
        var (saved, warning) = TranslationSources.SaveEdit(source, paths, item.Id, text);
        return item with { Translation = saved, Warning = warning };
    }

    public Task<TrialView> TrialsAsync(TranslationProject project, int count) => Task.Run(() =>
    {
        var (paths, loaded) = LoadSource(project);
        var source = loaded.Chunks.Take(count).ToList();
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
        jobs.EnsureIdle(slug);
        return await WithOutputLockAsync(slug, () =>
        {
            var saved = save();
            OutputLog.Write(logger, slug, saved.Output);
            return saved;
        });
    }

    public async Task<OutputFiles?> RebuildOutputAsync(TranslationProject project)
    {
        jobs.EnsureIdle(project.Slug);
        return await WithOutputLockAsync(project.Slug, () =>
        {
            // The stored project: a metadata save may have finished after the page took its snapshot.
            var current = store.Load(project.Slug) ?? project;
            var (paths, source) = LoadSource(current);
            var output = source.WriteOutput(current, paths, new ChunkStore(paths.Chunks));
            OutputLog.Write(logger, project.Slug, output);
            return output;
        });
    }

    private (ProjectPaths Paths, ITranslationSource Source) LoadSource(TranslationProject project)
    {
        var paths = Paths(project.Slug);
        return (paths, TranslationSources.Load(project, paths));
    }

    private (ProjectPaths Paths, ITranslationSource Source) LoadSource(string slug) => LoadSource(store.Existing(slug));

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

    public IReadOnlyList<FileInfo> OutputFiles(string slug)
    {
        var folder = new DirectoryInfo(Paths(slug).Output);
        return folder.Exists
            ? folder.GetFiles().Where(f => f.Extension is ".epub" or ".md" or ".xml").OrderBy(f => f.Name).ToList()
            : [];
    }
}

/// <summary>What the Review tab lists for a string table.</summary>
public sealed record CheckedLines(IReadOnlyList<SuspectLine> Suspects, IReadOnlyList<TranslatedViaLine> TranslatedVia);
