using System.Text;

namespace BookTranslator.Core.Books;

/// <summary>
/// A piece of a chapter. Oversized: a single sentence longer than the chunk size, kept whole. <c>Sources</c> gives,
/// per paragraph, the index of the paragraph it came from; null for the later pieces of a split paragraph.
/// </summary>
public sealed record Chunk(IReadOnlyList<string> Paragraphs, bool IsOversized, IReadOnlyList<int?> Sources);

/// <summary>Cuts a chapter into pieces of about N words, on paragraph (or, if needed, sentence) boundaries.</summary>
public static class Chunker
{
    public static List<Chunk> Split(IReadOnlyList<string> paragraphs, int maxWords, TextRules rules)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxWords);
        var result = new List<Chunk>();
        var current = new List<string>();
        var sources = new List<int?>();
        int words = 0;

        var pieces = paragraphs.SelectMany((p, index) =>
            SplitLong(p, maxWords, rules).Select((piece, i) => (Text: piece, Source: i == 0 ? index : (int?)null)));
        foreach (var (p, source) in pieces)
        {
            int w = rules.CountWords(p);
            if (words > 0 && words + w > maxWords)
            {
                result.Add(ToChunk(current, sources, words, maxWords));
                current = new List<string>();
                sources = new List<int?>();
                words = 0;
            }
            current.Add(p);
            sources.Add(source);
            words += w;
        }
        if (current.Count > 0) result.Add(ToChunk(current, sources, words, maxWords));
        return result;
    }

    private static Chunk ToChunk(List<string> paragraphs, List<int?> sources, int words, int maxWords) =>
        new(paragraphs, words > maxWords, sources);

    static IEnumerable<string> SplitLong(string paragraph, int maxWords, TextRules rules)
    {
        if (rules.CountWords(paragraph) <= maxWords) { yield return paragraph; yield break; }

        var sb = new StringBuilder();
        int w = 0;
        foreach (var sentence in rules.Sentences(paragraph))
        {
            int sw = rules.CountWords(sentence);
            if (w > 0 && w + sw > maxWords)
            {
                yield return sb.ToString().Trim();
                sb.Clear();
                w = 0;
            }
            sb.Append(sentence).Append(rules.SentenceGlue);
            w += sw;
        }
        if (sb.Length > 0) yield return sb.ToString().Trim();
    }
}
