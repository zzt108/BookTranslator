using System.Text.RegularExpressions;

namespace BookTranslator.Core.Books;

/// <summary>
/// The text helpers of the PDF reading classes: reference slots, white space, hyphens, the download-site watermark and
/// the gluing of two pieces of text. Plain functions with no dependency on the reader.
/// </summary>
internal static class PdfStrings
{
    private const char SoftHyphen = '\u00AD';

    private static readonly Regex Watermark = new(@"OceanofPDF\.com", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>The text without reference slots: what the reader of the page sees.</summary>
    public static string Visible(string text) => text.Replace(SourceBlock.ReferenceSlot.ToString(), "");

    /// <summary>Runs of white space become one space.</summary>
    public static string Collapsed(string text) => Regex.Replace(text, @"\s+", " ").Trim();

    /// <summary>The text without the watermark of a download site.</summary>
    public static string WithoutWatermark(string text) => Watermark.Replace(text, "").Trim();

    public static bool EndsHyphenated(string text) => text.Length > 0 && text[^1] is '-' or SoftHyphen;

    /// <summary>A Chinese, Japanese or Korean character: no space stands between two of them.</summary>
    public static bool IsCjk(char c) => c is >= '\u2E80' and <= '\u9FFF' or >= '\uF900' and <= '\uFAFF' or >= '\uFF00' and <= '\uFFEF';

    /// <summary>
    /// The words of a line with one space between them, except between two CJK characters (a reference slot between
    /// them does not count): the words of such a line are cut by the layout analysis, not by the writer.
    /// </summary>
    public static string JoinWords(IReadOnlyList<string> words)
    {
        var text = new System.Text.StringBuilder();
        foreach (var word in words)
        {
            if (text.Length > 0 && word.Length > 0)
            {
                int end = text.Length;
                while (end > 0 && text[end - 1] == SourceBlock.ReferenceSlot) end--;
                bool cjkBoth = end > 0 && IsCjk(text[end - 1]) && IsCjk(word[0]);
                if (!cjkBoth) text.Append(' ');
            }
            text.Append(word);
        }
        return text.ToString();
    }

    /// <summary>A line that starts in lower case goes on with the sentence of the line before it.</summary>
    public static bool ContinuesIn(string line) => line.Length > 0 && char.IsLower(line[0]);

    /// <summary>
    /// Glues two pieces of text. A hyphen at the end goes when the next piece goes on in lower case, also when
    /// reference slots follow the hyphen: the slots stay where they are.
    /// </summary>
    public static string Join(string text, string next, TextRules rules)
    {
        int end = text.Length;
        while (end > 0 && text[end - 1] == SourceBlock.ReferenceSlot) end--;
        return EndsHyphenated(text[..end]) && ContinuesIn(Visible(next))
            ? text[..(end - 1)] + text[end..] + next     // de-hyphenate: "trans-" + "lation"
            : text + rules.SentenceGlue + next;
    }
}
