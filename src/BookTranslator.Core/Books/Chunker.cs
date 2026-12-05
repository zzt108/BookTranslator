using System.Text;
using System.Text.RegularExpressions;

namespace BookTranslator.Core.Books;

/// <summary>A piece of a chapter. Oversized: a single sentence longer than the chunk size, kept whole.</summary>
public sealed record Chunk(IReadOnlyList<string> Paragraphs, bool IsOversized);

/// <summary>Cuts a chapter into pieces of about N words, on paragraph (or, if needed, sentence) boundaries.</summary>
public static class Chunker
{
    public static List<Chunk> Split(IReadOnlyList<string> paragraphs, int maxWords)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxWords);
        var result = new List<Chunk>();
        var current = new List<string>();
        int words = 0;

        foreach (var p in paragraphs.SelectMany(p => SplitLong(p, maxWords)))
        {
            int w = CountWords(p);
            if (words > 0 && words + w > maxWords)
            {
                result.Add(ToChunk(current, words, maxWords));
                current = new List<string>();
                words = 0;
            }
            current.Add(p);
            words += w;
        }
        if (current.Count > 0) result.Add(ToChunk(current, words, maxWords));
        return result;
    }

    private static Chunk ToChunk(List<string> paragraphs, int words, int maxWords) => new(paragraphs, words > maxWords);

    public static int CountWords(string s) => Regex.Matches(s, @"\S+").Count;

    static IEnumerable<string> SplitLong(string paragraph, int maxWords)
    {
        if (CountWords(paragraph) <= maxWords) { yield return paragraph; yield break; }

        var sb = new StringBuilder();
        int w = 0;
        foreach (var sentence in Regex.Split(paragraph, @"(?<=[.!?…])\s+"))
        {
            int sw = CountWords(sentence);
            if (w > 0 && w + sw > maxWords)
            {
                yield return sb.ToString().Trim();
                sb.Clear();
                w = 0;
            }
            sb.Append(sentence).Append(' ');
            w += sw;
        }
        if (sb.Length > 0) yield return sb.ToString().Trim();
    }
}
