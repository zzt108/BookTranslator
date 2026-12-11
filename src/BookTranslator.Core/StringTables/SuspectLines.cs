using BookTranslator.Core.Books;

namespace BookTranslator.Core.StringTables;

/// <summary>
/// Names the translated lines that pass the numbering and token checks but are most likely not translations.
/// </summary>
public static class SuspectLines
{
    public const string Unchanged = "unchanged";
    public const string SourceEchoed = "source echoed";
    public const string Repeated = "repeated";

    /// <summary>Not found by <see cref="Check"/>: the stored warning says the line was given up.</summary>
    public const string GivenUp = "given up";

    private const string SentenceEnds = ".!?…。！？";
    private const string Closers = "\"'“”„‘’«»‹›)]}」』）》";

    /// <summary>
    /// One entry per line: why it is suspect, or null. A null translation is skipped. Any run of whitespace, a no-break
    /// space included, compares as one plain space.
    /// </summary>
    public static IReadOnlyList<string?> Check(
        TokenRules rules, IReadOnlyList<string> sources, IReadOnlyList<string?> translations, TextRules sourceRules)
    {
        var repeated = translations
            .OfType<string>()
            .Select(Plain)
            .GroupBy(t => t, StringComparer.Ordinal)
            .Where(g => g.Count() >= 3 && TokenCheck.CountWords(rules, g.Key, TextRules.Spaced) >= 3)
            .Select(g => g.Key)
            .ToHashSet(StringComparer.Ordinal);

        var reasons = new string?[sources.Count];
        for (int i = 0; i < sources.Count; i++)
        {
            if (translations[i] is not { } stored) continue;
            var translation = Plain(stored);
            var source = Plain(sources[i]);
            int words = TokenCheck.CountWords(rules, source, sourceRules);

            if (translation == source && words >= 4 && EndsLikeSentence(rules, source))
                reasons[i] = Unchanged;
            else if (words >= 3 && translation.Length > source.Length
                     && translation.StartsWith(source, StringComparison.Ordinal))
                reasons[i] = SourceEchoed;
            else if (repeated.Contains(translation))
                reasons[i] = Repeated;
        }
        return reasons;
    }

    private static string Plain(string text) =>
        string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static bool EndsLikeSentence(TokenRules rules, string text)
    {
        var bare = rules.Token.Replace(text, "");
        int end = bare.Length - 1;
        while (end >= 0 && (char.IsWhiteSpace(bare[end]) || Closers.Contains(bare[end]))) end--;
        return end >= 0 && SentenceEnds.Contains(bare[end]);
    }
}
