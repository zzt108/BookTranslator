namespace BookTranslator.Core.Books;

/// <summary>The authors a source declares, without the placeholders some tools write for "no author".</summary>
public static class SourceAuthors
{
    private static readonly HashSet<string> Placeholders =
        new(["Unknown Author", "Unknown", "Ismeretlen"], StringComparer.OrdinalIgnoreCase);

    public static IReadOnlyList<string> Usable(IReadOnlyList<string> declared) =>
        declared.Where(a => !Placeholders.Contains(a.Trim())).ToList();
}
