namespace BookTranslator.Core.Books;

/// <summary>The text of the authors field: several authors are separated by <c>&amp;</c>, as in Calibre.</summary>
public static class AuthorList
{
    /// <summary>Splits at '&amp;', trims, drops blank parts; null when nothing is left ("from the source").</summary>
    public static IReadOnlyList<string>? Parse(string? text)
    {
        var authors = (text ?? "").Split('&', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        return authors.Length == 0 ? null : authors;
    }

    public static string Format(IReadOnlyList<string> authors) => string.Join(" & ", authors);
}
