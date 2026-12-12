using System.Text;
using System.Text.RegularExpressions;

namespace BookTranslator.Core.Books;

/// <summary>
/// How a language writes words and sentences. Chosen by the language of a text, never by its characters, so that the
/// chunks of a started run in another language stay where they are.
/// </summary>
public sealed class TextRules
{
    private static readonly Regex SpacedSentenceEnd = new(@"(?<=[.!?…])\s+");

    // Chinese marks need no space after them; Latin ones do. A match is the end of one sentence, its space included.
    private static readonly Regex ChineseSentenceEnd =
        new(@"(?:[。！？…][。！？….!?」』”’）》]*|[.!?][。！？….!?」』”’）》]*(?=\s))\s*");

    private static readonly Regex SpacedLineEnd = new(@"[.!?…:”""’)\]»›]$");

    private static readonly Regex ChineseLineEnd = new(@"[。！？…」』”’）》]$");

    private static readonly Regex SpacedParagraphStart = new(@"^[\p{Lu}""“‘'\-–—]");

    private readonly bool _chinese;

    private TextRules(bool chinese) => _chinese = chinese;

    /// <summary>Words are separated by white space.</summary>
    public static TextRules Spaced { get; } = new(chinese: false);

    /// <summary>Every ideograph is a word.</summary>
    public static TextRules Chinese { get; } = new(chinese: true);

    /// <summary>Case and edge whitespace of the language name do not count.</summary>
    public static TextRules For(string language) =>
        string.Equals(language.Trim(), "Chinese", StringComparison.OrdinalIgnoreCase) ? Chinese : Spaced;

    /// <summary>What stands between two sentences put together again.</summary>
    public string SentenceGlue => _chinese ? "" : " ";

    /// <summary>Whether a line ends a sentence. Chinese text also has Latin marks in it.</summary>
    public bool EndsSentence(string line) =>
        SpacedLineEnd.IsMatch(line) || _chinese && ChineseLineEnd.IsMatch(line);

    /// <summary>Whether a line can be the first of a paragraph. Chinese has no upper case, so any line can.</summary>
    public bool StartsParagraph(string line) => _chinese || SpacedParagraphStart.IsMatch(line);

    public int CountWords(string text) => _chinese ? CountChineseWords(text) : Regex.Matches(text, @"\S+").Count;

    /// <summary>A Chinese sentence keeps the white space after it.</summary>
    public IReadOnlyList<string> Sentences(string paragraph)
    {
        if (!_chinese) return SpacedSentenceEnd.Split(paragraph);

        var sentences = new List<string>();
        int start = 0;
        foreach (Match end in ChineseSentenceEnd.Matches(paragraph))
        {
            sentences.Add(paragraph[start..(end.Index + end.Length)]);
            start = end.Index + end.Length;
        }
        if (start < paragraph.Length) sentences.Add(paragraph[start..]);
        return sentences;
    }

    public static int CountIdeographs(string text)
    {
        int count = 0;
        foreach (var rune in text.EnumerateRunes())
            if (IsIdeograph(rune)) count++;
        return count;
    }

    private static bool IsIdeograph(Rune rune) => rune.Value is
        0x3007 or (>= 0x3400 and <= 0x4DBF) or (>= 0x4E00 and <= 0x9FFF) or (>= 0xF900 and <= 0xFAFF)
        or (>= 0x20000 and <= 0x3FFFF);

    private static bool IsSeparator(Rune rune) =>
        Rune.IsWhiteSpace(rune)
        || (rune.Value is (>= 0x3000 and <= 0x303F) or (>= 0xFF00 and <= 0xFF65) && !Rune.IsLetterOrDigit(rune));

    private static int CountChineseWords(string text)
    {
        int words = 0;
        bool inWord = false; // the current run of other characters is already counted
        foreach (var rune in text.EnumerateRunes())
        {
            if (IsIdeograph(rune))
            {
                words++;
                inWord = false;
            }
            else if (IsSeparator(rune)) inWord = false;
            else if (!inWord && Rune.IsLetterOrDigit(rune))
            {
                words++;
                inWord = true;
            }
        }
        return words;
    }
}
