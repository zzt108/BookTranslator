using System.Text;
using System.Text.RegularExpressions;

namespace BookTranslator;

/// <summary>Cuts a chapter into pieces of about N words, on paragraph (or, if needed, sentence) boundaries.</summary>
public static class Chunker
{
    public static List<List<string>> Split(IReadOnlyList<string> paragraphs, int maxWords)
    {
        var result = new List<List<string>>();
        var current = new List<string>();
        int words = 0;

        foreach (var p in paragraphs.SelectMany(p => SplitLong(p, maxWords)))
        {
            int w = CountWords(p);
            if (words > 0 && words + w > maxWords)
            {
                result.Add(current);
                current = new List<string>();
                words = 0;
            }
            current.Add(p);
            words += w;
        }
        if (current.Count > 0) result.Add(current);
        return result;
    }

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
