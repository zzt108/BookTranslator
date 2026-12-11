namespace BookTranslator.Core.Books;

/// <summary>
/// One entry of a table of contents. <paramref name="Chapter"/> and <paramref name="Paragraph"/> are the 0-based
/// target; <paramref name="Level"/> starts at 1.
/// </summary>
public sealed record TocEntry(string Label, int Level, int Chapter, int Paragraph);
