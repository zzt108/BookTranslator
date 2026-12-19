using System.Security.Cryptography;
using BookTranslator.Core.Books;
using BookTranslator.Core.Languages;
using BookTranslator.Core.Platform;
using BookTranslator.Core.StringTables;
using BookTranslator.Core.Translation;

namespace BookTranslator.Core.Projects;

public interface IProjectStore
{
    Task<ReceivedBook> ReceiveAsync(string fileName, Stream content, CancellationToken ct);
    IReadOnlyList<TranslationProject> FindBySource(string sha256);
    TranslationProject CreateFrom(ReceivedBook book);
    void Discard(ReceivedBook book);
    void ClearReceived();
    Task<TranslationProject> CreateAsync(string fileName, Stream content, CancellationToken ct);
    void Delete(string slug);
    TranslationProject CloneWithProfile(string slug, string profileId, string title);
    TranslationProject? Load(string slug);
    void Save(TranslationProject project);
    void SaveSettings(TranslationProject project);
    Task<TranslationProject> AddSupportingAsync(
        string slug, string fileName, string language, Stream content, CancellationToken ct);
    TranslationProject RemoveSupporting(string slug, string sha256);
    TranslationProject MoveSupporting(string slug, string sha256, bool up);
    IReadOnlyList<TranslationProject> List();
    ProjectPaths PathsFor(string slug);
}

/// <summary>One folder per project under the projects root.</summary>
public sealed class FileProjectStore(Func<string> projectsRoot, IFolderRecycler recycler, TimeProvider? time = null)
    : IProjectStore
{
    private readonly TimeProvider _time = time ?? TimeProvider.System;

    private static readonly string[] Extensions = [".epub", ".pdf", ".docx", ".md", ".txt", ".xml"];
    private const int StringTableChunkWords = 300;
    private const string IncomingFolder = ".incoming";


    private string Incoming => Path.Combine(projectsRoot(), IncomingFolder);

    public async Task<ReceivedBook> ReceiveAsync(string fileName, Stream content, CancellationToken ct)
    {
        var safeName = SanitizeFileName(fileName);
        var id = Guid.NewGuid().ToString("N");
        var folder = Path.Combine(Incoming, id);
        Directory.CreateDirectory(folder);
        try
        {
            var received = Path.Combine(folder, safeName);
            var sha256 = await WriteHashedAsync(content, received, ct);
            if (new FileInfo(received).Length == 0) throw new NotSupportedException("The file is empty.");
            if (TranslationSources.IsStringTable(safeName))
                await Task.Run(() => EnsureStringTable(received), ct);
            else
                await Task.Run(() => EnsureBook(received), ct);
            return new ReceivedBook(id, safeName, sha256);
        }
        catch
        {
            DeleteFolder(folder); // a half-received book is useless
            throw;
        }
    }

    private static async Task<string> WriteHashedAsync(Stream content, string path, CancellationToken ct)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        await using var target = File.Create(path);
        var buffer = new byte[81920];
        int read;
        while ((read = await content.ReadAsync(buffer, ct)) > 0)
        {
            hash.AppendData(buffer, 0, read);
            await target.WriteAsync(buffer.AsMemory(0, read), ct);
        }
        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }

    /// <summary>A string table that cannot be translated is refused before it can become a project.</summary>
    private static void EnsureStringTable(string path)
    {
        try { StringTableFormats.Detect(path).Read(path); }
        catch (InvalidStringTableException ex) { throw new NotSupportedException(ex.Message, ex); }
    }

    /// <summary>A book that cannot be read, or holds no text, is refused before it can become a project.</summary>
    private static void EnsureBook(string path)
    {
        Book book;
        try { book = BookReader.Read(path, pdfPagesPerChapter: 1, TextRules.Spaced); }
        // a locked file or a full disk is not a broken book
        catch (Exception ex) when (ex is not (IOException or UnauthorizedAccessException or OutOfMemoryException))
        {
            throw new NotSupportedException($"The book cannot be read: {ex.Message}", ex);
        }
        if (book.Chapters.Count == 0)
            throw new NotSupportedException("No text found in the book (a scanned PDF needs OCR first).");
    }

    /// <summary>
    /// The projects whose book has this content. A project made before the hash was recorded gets it computed and
    /// saved first; a missing source file gives no hash and no error.
    /// </summary>
    public IReadOnlyList<TranslationProject> FindBySource(string sha256) =>
        List()
            .Select(WithRecordedHash)
            .Where(p => string.Equals(p.SourceSha256, sha256, StringComparison.Ordinal))
            .ToList();

    private TranslationProject WithRecordedHash(TranslationProject project)
    {
        if (project.SourceSha256 is not null) return project;
        string hash;
        try
        {
            using var source = File.OpenRead(PathsFor(project.Slug).Source(project.SourceFile));
            hash = Convert.ToHexStringLower(SHA256.HashData(source));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) // includes a missing file
        {
            return project;
        }

        // Reload right before writing: only the hash changes, a settings change made meanwhile is kept.
        var current = Load(project.Slug) ?? project;
        var saved = current with { SourceSha256 = hash };
        Save(saved);
        return saved;
    }

    public TranslationProject CreateFrom(ReceivedBook book)
    {
        var folder = IncomingPath(book);
        var slug = ProjectSlug.Create(book.FileName, s => Directory.Exists(Path.Combine(projectsRoot(), s)));
        var paths = PathsFor(slug);
        Directory.CreateDirectory(paths.Root);
        try
        {
            Directory.Move(folder, paths.SourceFolder);
        }
        catch
        {
            // An empty folder is not listed but would take the slug, so the next project of this book became <slug>-2.
            // Best effort: the move's own error is the one to report.
            try
            {
                if (!Directory.EnumerateFileSystemEntries(paths.Root).Any()) Directory.Delete(paths.Root);
            }
            catch (Exception cleanup) when (cleanup is IOException or UnauthorizedAccessException)
            {
            }
            throw;
        }

        var project = new TranslationProject
        {
            Slug = slug,
            Title = Path.GetFileNameWithoutExtension(book.FileName),
            SourceFile = book.FileName,
            SourceSha256 = book.Sha256,
            CreatedAt = _time.GetUtcNow(),
        };
        if (TranslationSources.IsStringTable(book.FileName))
            project = project with { ChunkWords = StringTableChunkWords };
        Save(project);
        return project;
    }

    public void Discard(ReceivedBook book) => DeleteFolder(IncomingPath(book));

    public void ClearReceived() => DeleteFolder(Incoming);

    public async Task<TranslationProject> CreateAsync(string fileName, Stream content, CancellationToken ct) =>
        CreateFrom(await ReceiveAsync(fileName, content, ct));

    /// <summary>
    /// Makes a new project from <paramref name="slug"/> with another profile: copies <c>source/</c>,
    /// <c>glossary.txt</c>, <c>tags.json</c> and <c>trials/</c> byte for byte, never the run state.
    /// <c>project.json</c> is written last, so a failed copy leaves no listed project; the half-made folder is deleted
    /// (best effort).
    /// </summary>
    public TranslationProject CloneWithProfile(string slug, string profileId, string title)
    {
        var original = this.Existing(slug);
        var from = PathsFor(slug);
        var newSlug = ProjectSlug.FromText(title, s => Directory.Exists(Path.Combine(projectsRoot(), s)));
        var to = PathsFor(newSlug);
        try
        {
            Directory.CreateDirectory(to.Root);
            CopyFolder(from.SourceFolder, to.SourceFolder);
            if (File.Exists(from.Glossary)) File.Copy(from.Glossary, to.Glossary);
            if (File.Exists(from.Tags)) File.Copy(from.Tags, to.Tags);
            CopyFolder(from.Trials, to.Trials);
            var clone = original with { Slug = newSlug, Title = title, ProfileId = profileId, CreatedAt = _time.GetUtcNow() };
            Save(clone);
            return clone;
        }
        catch
        {
            DeleteFolder(to.Root);
            throw;
        }
    }

    /// <summary>Copies a folder recursively; a folder that does not exist is nothing to copy.</summary>
    private static void CopyFolder(string from, string to)
    {
        if (!Directory.Exists(from)) return;
        Directory.CreateDirectory(to);
        foreach (var file in Directory.EnumerateFiles(from))
            File.Copy(file, Path.Combine(to, Path.GetFileName(file)));
        foreach (var folder in Directory.EnumerateDirectories(from))
            CopyFolder(folder, Path.Combine(to, Path.GetFileName(folder)));
    }

    /// <summary>
    /// Moves the whole project folder to the Recycle Bin. Refused, with nothing moved, when there is no such project
    /// or a file of it is in use. Windows will not rename a folder while a file inside it is open, so a rename to
    /// <c>&lt;slug&gt;.deleting</c> and back is the probe for "in use". A leftover <c>&lt;slug&gt;.deleting</c> from an
    /// earlier failed delete is refused with its own message, since the probe cannot run while it is there.
    /// </summary>
    public void Delete(string slug)
    {
        var paths = PathsFor(slug);
        this.Existing(slug);

        var probe = paths.Root + ".deleting";
        var probeName = Path.GetFileName(probe);
        if (Directory.Exists(probe) || File.Exists(probe))
            throw new IOException(
                $"A folder left over from an earlier delete is in the way: rename or remove {probeName} in the projects folder.");

        try
        {
            Directory.Move(paths.Root, probe);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new IOException("A file of this project is in use; close it and try again.", ex);
        }

        MoveBack(probe, paths.Root);
        recycler.Recycle(paths.Root); // the original path, so a restore puts it back under its own name
    }

    /// <summary>
    /// Undoes the probe's rename. Synced folders (OneDrive), the indexer or a virus scanner can hold the folder for a
    /// moment, so it retries; if it still fails, the project is not recycled and the message names the folder to rename.
    /// </summary>
    private static void MoveBack(string probe, string root)
    {
        for (var attempt = 0; ; attempt++)
        {
            if (attempt > 0) Thread.Sleep(100);
            try
            {
                Directory.Move(probe, root);
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                if (attempt < 4) continue;
                throw new IOException(
                    $"The project folder was left as {Path.GetFileName(probe)}; rename it back to {Path.GetFileName(root)} " +
                    "in the projects folder, then try again.", ex);
            }
        }
    }

    /// <summary>The id is made by this store; it is checked anyway before it becomes part of a path.</summary>
    private string IncomingPath(ReceivedBook book) =>
        book.Id.Length == 32 && book.Id.All(Uri.IsHexDigit)
            ? Path.Combine(Incoming, book.Id)
            : throw new ArgumentException($"Invalid received book id: {book.Id}", nameof(book));

    /// <summary>
    /// Best effort, for the temporary place only. Synced folders (OneDrive) can leave read-only attributes behind and
    /// can hold a folder for a moment while they sync it, so it retries; what still stays is cleared at the next start.
    /// </summary>
    private static void DeleteFolder(string folder)
    {
        for (var attempt = 0; attempt < 5 && Directory.Exists(folder); attempt++)
        {
            if (attempt > 0) Thread.Sleep(100);
            try
            {
                foreach (var entry in new DirectoryInfo(folder).EnumerateFileSystemInfos("*", SearchOption.AllDirectories))
                    entry.Attributes &= ~FileAttributes.ReadOnly;
                Directory.Delete(folder, recursive: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // try again; give up silently after the last attempt
            }
        }
    }

    /// <summary>
    /// The folder name wins over the stored one: a folder copied by hand must not write into the original. A project
    /// without a creation time gets the folder's; this is not written back (a later <see cref="Save"/> fixes it).
    /// </summary>
    public TranslationProject? Load(string slug) =>
        ProjectSlug.IsValid(slug) && Json.Read<TranslationProject>(PathsFor(slug).ProjectJson) is { } project
            ? project with { Slug = slug, CreatedAt = project.CreatedAt ?? FolderTime(slug) }
            : null;

    private DateTimeOffset FolderTime(string slug) =>
        new(Directory.GetCreationTimeUtc(PathsFor(slug).Root), TimeSpan.Zero);

    public void Save(TranslationProject project) => Json.Write(PathsFor(project.Slug).ProjectJson, project);

    /// <summary>
    /// Saves the settings form of a project. The form does not edit the supporting sources and its copy may be older
    /// than a change of them, so the stored list is kept.
    /// </summary>
    public void SaveSettings(TranslationProject project) =>
        Save(project with { SupportingSources = Load(project.Slug)?.SupportingSources ?? project.SupportingSources });

    /// <summary>
    /// Adds a supporting source to a string table project. Refused, with nothing stored, for a book project, a file of
    /// another format and a content the project already has.
    /// </summary>
    public async Task<TranslationProject> AddSupportingAsync(
        string slug, string fileName, string language, Stream content, CancellationToken ct)
    {
        var project = this.Existing(slug);
        if (!TranslationSources.IsStringTable(project.SourceFile))
            throw new InvalidOperationException("Only a string table can have supporting sources.");
        var canonicalLanguage = UserLanguages.Canonical(language ?? "");
        var safeName = SanitizeFileName(fileName);
        if (!TranslationSources.IsStringTable(safeName))
            throw new NotSupportedException("Unsupported format (only .xml).");
        // would split the line warnings that name the file
        if (safeName.Contains("; line ", StringComparison.Ordinal))
            throw new NotSupportedException("The file name cannot hold \"; line \", rename the file.");

        var folder = Path.Combine(Incoming, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var received = Path.Combine(folder, safeName);
            var sha256 = await WriteHashedAsync(content, received, ct);
            project = WithRecordedHash(project);
            if (sha256 == project.SourceSha256)
                throw new InvalidOperationException("This file is already the primary source.");
            if (project.SupportingSources.Any(s => s.Sha256 == sha256))
                throw new InvalidOperationException("This file is already a supporting source.");
            var paths = PathsFor(slug);
            await Task.Run(() => EnsureSameFormat(received, paths.Source(project.SourceFile)), ct);

            var added = new SupportingSource(safeName, canonicalLanguage, sha256);
            var target = paths.Supporting(added);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Move(received, target, overwrite: true);
            var current = this.Existing(slug);
            var saved = current with { SupportingSources = [.. current.SupportingSources, added] };
            Save(saved);
            return saved;
        }
        finally
        {
            DeleteFolder(folder);
        }
    }

    public TranslationProject RemoveSupporting(string slug, string sha256)
    {
        var project = this.Existing(slug);
        if (project.SupportingSources.FirstOrDefault(s => s.Sha256 == sha256) is not { } source) return project;
        var saved = project with { SupportingSources = [.. project.SupportingSources.Where(s => s != source)] };
        Save(saved);
        DeleteFolder(Path.GetDirectoryName(PathsFor(slug).Supporting(source))!);
        return saved;
    }

    /// <summary>Swaps with the neighbour; nothing happens at the end of the list.</summary>
    public TranslationProject MoveSupporting(string slug, string sha256, bool up)
    {
        var project = this.Existing(slug);
        var list = project.SupportingSources.ToList();
        int from = list.FindIndex(s => s.Sha256 == sha256);
        int to = up ? from - 1 : from + 1;
        if (from < 0 || to < 0 || to >= list.Count) return project;
        (list[from], list[to]) = (list[to], list[from]);
        var saved = project with { SupportingSources = list };
        Save(saved);
        return saved;
    }

    private static void EnsureSameFormat(string path, string primary)
    {
        try
        {
            var format = StringTableFormats.Detect(path);
            var expected = StringTableFormats.Detect(primary);
            if (format.Name != expected.Name)
                throw new NotSupportedException($"The file is a {format.Name}, the primary source a {expected.Name}.");
            format.Read(path);
        }
        catch (InvalidStringTableException ex) { throw new NotSupportedException(ex.Message, ex); }
    }

    public IReadOnlyList<TranslationProject> List()
    {
        if (!Directory.Exists(projectsRoot())) return [];
        return Directory.EnumerateDirectories(projectsRoot())
            .Select(folder => Load(Path.GetFileName(folder)))
            .OfType<TranslationProject>()
            .OrderBy(p => p.Title, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(p => p.Slug, StringComparer.Ordinal)
            .ToList();
    }

    public ProjectPaths PathsFor(string slug) =>
        ProjectSlug.IsValid(slug)
            ? new ProjectPaths(Path.Combine(projectsRoot(), slug))
            : throw new ArgumentException($"Invalid project name: {slug}", nameof(slug));

    /// <summary>The browser's file name is data: no folder part and no invalid characters survive.</summary>
    private static string SanitizeFileName(string fileName)
    {
        var name = fileName[(fileName.LastIndexOfAny(['/', '\\']) + 1)..];
        name = string.Concat(name.Split(Path.GetInvalidFileNameChars())).Trim().TrimStart('.');
        var extension = Path.GetExtension(name).ToLowerInvariant();
        if (!Extensions.Contains(extension))
            throw new NotSupportedException("Unsupported format (only .epub, .pdf, .docx, .md, .txt and .xml).");
        var stem = Path.GetFileNameWithoutExtension(name);
        if (stem.Length > 100) stem = stem[..100];
        return (stem.Length == 0 ? "book" : stem) + extension;
    }
}
