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

    /// <summary>The title in the target language; null until a run proposes it or the user types it.</summary>
    public string? TranslatedTitle { get; init; }

    private readonly IReadOnlyList<string>? _authors;

    /// <summary>
    /// The authors in the output, in order; null = the usable authors of the source. An empty list is stored as
    /// null, so a JSON <c>"authors": []</c> reads as null too.
    /// </summary>
    public IReadOnlyList<string>? Authors
    {
        get => _authors;
        init => _authors = value is { Count: > 0 } ? value : null;
    }

    /// <summary>
    /// When the project was created, UTC. Set by the store for new projects; the store fills it from the folder's
    /// creation time when reading a project made before it was recorded.
    /// </summary>
    public DateTimeOffset? CreatedAt { get; init; }

    /// <summary>SHA-256 of the source file, lower-case hex; null for projects made before it was recorded.</summary>
    public string? SourceSha256 { get; init; }

    /// <summary>
    /// Further sources of a string table, in the order they are tried for a string the primary source cannot give.
    /// </summary>
    public IReadOnlyList<SupportingSource> SupportingSources { get; init; } = [];

    /// <summary>
    /// The same project with new languages. The translated title belongs to the language pair, so it is cleared when
    /// <paramref name="from"/> or <paramref name="to"/> is another language (case and edge whitespace do not count).
    /// </summary>
    public TranslationProject WithLanguages(string from, string to)
    {
        bool same = SameLanguage(From, from) && SameLanguage(To, to);
        return same
            ? this
            : this with { From = from, To = to, TranslatedTitle = null };
    }

    /// <summary>The same project with another translated title, trimmed; a blank one is none.</summary>
    public TranslationProject WithTitle(string? translatedTitle) =>
        this with { TranslatedTitle = string.IsNullOrWhiteSpace(translatedTitle) ? null : translatedTitle.Trim() };

    public TranslationProject WithAuthors(IReadOnlyList<string>? authors) => this with { Authors = authors };

    private static bool SameLanguage(string a, string b) =>
        string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);
}
