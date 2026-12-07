using BookTranslator.Core.Books;
using BookTranslator.Core.Projects;

namespace BookTranslator.Core.Translation;

public sealed record SourceChunk(ChunkId Id, Chunk Chunk)
{
    public string Text => string.Join("\n\n", Chunk.Paragraphs);
}

/// <summary>A project's book, cut into chunks in reading order.</summary>
public sealed record ChunkedBook(Book Book, IReadOnlyList<SourceChunk> Chunks)
{
    public static ChunkedBook Load(TranslationProject project, ProjectPaths paths)
    {
        var book = BookReader.Read(paths.Source(project.SourceFile), project.PdfPagesPerChapter);
        var chunks = book.Chapters
            .SelectMany((chapter, c) => Chunker.Split(chapter.Paragraphs, project.ChunkWords)
                .Select((chunk, i) => new SourceChunk(new ChunkId(c + 1, i + 1), chunk)))
            .ToList();
        return new ChunkedBook(book, chunks);
    }
}

/// <summary>
/// <paramref name="NotDeleted"/> names old output files that could not be deleted (open or read-only).
/// <paramref name="PathNote"/> says why the full path of the output is over <see cref="OutputName.MaxFullPath"/>; null when it is not.
/// </summary>
public sealed record OutputFiles(string Epub, string Markdown, IReadOnlyList<string> NotDeleted, string? PathNote = null);

public static class OutputBuilder
{
    /// <summary>Writes EPUB and Markdown from the chunks present; null when there is none.</summary>
    public static OutputFiles? Write(ChunkedBook book, TranslationProject project, ProjectPaths paths)
    {
        var store = new ChunkStore(paths.Chunks);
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
        return new OutputFiles(epub, markdown, DeleteOthers(paths.Output, [epub, markdown]), PathNoteFor(markdown));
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
