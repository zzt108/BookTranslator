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

public sealed record OutputFiles(string Epub, string Markdown);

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
        var files = new OutputFiles(
            paths.OutputFile(project.SourceFile, code, "epub"),
            paths.OutputFile(project.SourceFile, code, "md"));
        Directory.CreateDirectory(paths.Output);
        AtomicFile.WriteAllText(files.Markdown, MarkdownWriter.ToMarkdown(book.Book.Title, chapters));
        EpubWriter.Write(files.Epub, book.Book.Title, code, chapters);
        return files;
    }
}
