namespace BookTranslator.Core.Projects;

/// <summary>The settings of one book, stored in <c>project.json</c>.</summary>
public sealed record TranslationProject
{
    public required string Slug { get; init; }
    public required string Title { get; init; }
    public required string SourceFile { get; init; }
    public string From { get; init; } = "English";
    public string To { get; init; } = "Hungarian";
    public int ChunkWords { get; init; } = 800;
    public int PdfPagesPerChapter { get; init; } = 15;
    public string ProfileId { get; init; } = "qwen36-35b-a3b-q6k";
}
