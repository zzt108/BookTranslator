namespace BookTranslator.Core.Translation;

/// <summary>Decides whether a model's answer to "translate this title" is a title.</summary>
public static class TitleAnswer
{
    private const int MinimumLimit = 30;
    private const int LimitFactor = 3;

    private static readonly Dictionary<char, char[]> Quotes = new()
    {
        ['"'] = ['"'],
        ['„'] = ['”', '"'],
        ['“'] = ['”'],
        ['«'] = ['»'],
        ['»'] = ['«'],
    };

    /// <summary>
    /// The title, or null with the <paramref name="rejection"/> reason: the answer has to be one single line, at most
    /// three times as long as the original title (and at least 30 characters are always allowed).
    /// Surrounding quotes are removed first.
    /// </summary>
    public static string? Accept(IReadOnlyList<string> paragraphs, string originalTitle, out string rejection)
    {
        rejection = "";
        if (paragraphs.Count != 1 || paragraphs[0].Contains('\n') || paragraphs[0].Contains('\r'))
        {
            rejection = "it is not a single line.";
            return null;
        }

        var title = Unquote(paragraphs[0].Trim());
        int limit = Math.Max(LimitFactor * originalTitle.Trim().Length, MinimumLimit);
        if (title.Length == 0)
        {
            rejection = "it is empty.";
            return null;
        }
        if (title.Length > limit)
        {
            rejection = $"it is longer than {limit} characters.";
            return null;
        }
        return title;
    }

    private static string Unquote(string text) =>
        text.Length >= 2 && Quotes.TryGetValue(text[0], out var closers) && closers.Contains(text[^1])
            ? text[1..^1].Trim()
            : text;
}
