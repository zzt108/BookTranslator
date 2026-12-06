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

/// <summary><paramref name="NotDeleted"/> names old output files that could not be deleted (open or read-only).</summary>
public sealed record OutputFiles(string Epub, string Markdown, IReadOnlyList<string> NotDeleted);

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
            Path.GetFileNameWithoutExtension(project.SourceFile));
        var epub = paths.OutputFile(stem, "epub");
        var markdown = paths.OutputFile(stem, "md");
        Directory.CreateDirectory(paths.Output);
        AtomicFile.WriteAllText(markdown, MarkdownWriter.ToMarkdown(title, chapters));
        EpubWriter.Write(epub, title, code, book.Book.Authors, chapters);
        return new OutputFiles(epub, markdown, DeleteOthers(paths.Output, [epub, markdown]));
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
