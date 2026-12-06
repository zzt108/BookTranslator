namespace BookTranslator.Core.Books;

/// <summary>One chapter = a list of plain-text paragraphs.</summary>
public sealed record Chapter(List<string> Paragraphs);

public sealed record Book(string Title, List<Chapter> Chapters);
