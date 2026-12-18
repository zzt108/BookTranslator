namespace BookTranslator.Core.Books;

/// <summary>One chapter = a list of plain-text paragraphs.</summary>
public sealed record Chapter(List<string> Paragraphs);

/// <summary><paramref name="Authors"/> are the authors the source book names; empty when it names none.</summary>
/// <summary><paramref name="Toc"/> is the table of contents of the source; null or empty when it has none.</summary>
/// <summary><paramref name="ReadNote"/> is a one-line note on how the source was read (PDF footnote counts); null for other formats.</summary>
public sealed record Book(string Title, List<Chapter> Chapters, IReadOnlyList<string> Authors,
                          IReadOnlyList<TocEntry>? Toc = null, string? ReadNote = null);
