using System.Text;
using System.Text.RegularExpressions;

namespace BookTranslator.Core.Books;

/// <summary>
/// The footnote marks in the body lines of a PDF page (spec 3.6): a clearly smaller raised digit run inside a word, a
/// raised mark the mark step attached to the line, or a <c>*</c>, <c>**</c>, <c>†</c>, <c>‡</c> glued to the end of a
/// word. The k-th mark of a label pairs with the k-th note of that label on the page: the mark becomes a
/// <see cref="SourceBlock.ReferenceSlot"/> and the note's key goes into <see cref="PdfLine.References"/>. A mark
/// without a note stays its printed text. A line without geometry has no marks.
/// </summary>
internal static class PdfFootnoteMarks
{
    /// <summary>
    /// A small digit counts as a mark unless its baseline is more than this share of the body size below the line's
    /// baseline (0.5 pt at a 12 pt body). Raised and on-the-baseline digits count on purpose: the OCR layer of some
    /// scans leaves marks on the baseline (spec 3.6).
    /// </summary>
    public const double MarkDropRatio = 1.0 / 24;

    private static readonly Regex GluedSymbol = new(@"(?<=[^*†‡])(\*\*|\*|†|‡)$", RegexOptions.CultureInvariant);

    /// <summary>
    /// Replaces the paired marks of a page's body lines, in place, and adds the keys of the linked notes to
    /// <paramref name="linked"/>.
    /// </summary>
    public static void Link(List<PdfLine> lines, IReadOnlyList<PdfNote> pageNotes, PdfBookMetrics metrics,
                            ISet<string> linked)
    {
        if (metrics.BodySize <= 0) return;
        var counts = new Dictionary<string, int>();
        string? Pair(string label)
        {
            counts[label] = counts.GetValueOrDefault(label) + 1;
            var note = pageNotes.Where(n => n.Label == label).Skip(counts[label] - 1).FirstOrDefault();
            if (note is not null) linked.Add(note.Key);
            return note?.Key;
        }

        for (int i = 0; i < lines.Count; i++)
            if (lines[i].HasGeometry && Marked(lines[i], metrics.BodySize, Pair) is { } marked) lines[i] = marked;
    }

    /// <summary>The line with its marks resolved, or null when it has none.</summary>
    private static PdfLine? Marked(PdfLine line, double bodySize, Func<string, string?> pair)
    {
        var words = line.Words;
        bool any = line.Marks.Count > 0;
        var tokens = new List<string>();
        var references = new List<string>();

        void Put(StringBuilder text, string label)
        {
            if (pair(label) is { } key)
            {
                text.Append(SourceBlock.ReferenceSlot);
                references.Add(key);
            }
            else text.Append(label);
            any = true;
        }

        for (int w = 0; w < words.Count; w++)
        {
            var word = words[w];
            var text = new StringBuilder();
            AppendWithRaisedDigits(word, line.Baseline, bodySize, text, Put);

            if (GluedSymbol.Match(text.ToString()) is { Success: true } glued)
            {
                text.Length -= glued.Length;
                Put(text, glued.Value);
            }

            // marks of their own line stand after the last word that starts left of them
            foreach (var mark in line.Marks.Where(m => OwnerOf(words, m) == w)) Put(text, mark.Text);
            tokens.Add(text.ToString());
        }
        if (!any) return null;
        return line with { Text = PdfStrings.WithoutWatermark(PdfStrings.JoinWords(tokens)), References = references };
    }

    /// <summary>
    /// Appends the word's text; a run of raised small digits in it is a mark. A letter may stand for several
    /// characters (a ligature) but never is a digit then. A word whose text does not match its letters is taken as it is.
    /// </summary>
    private static void AppendWithRaisedDigits(PdfWord word, double baseline, double bodySize, StringBuilder text,
                                               Action<StringBuilder, string> put)
    {
        if (word.Letters.Sum(l => l.Text.Length) != word.Text.Length)
        {
            text.Append(word.Text);
            return;
        }
        var run = new StringBuilder();
        for (int i = 0; i <= word.Letters.Count; i++)
        {
            bool raised = i < word.Letters.Count && IsRaisedDigit(word.Letters[i], baseline, bodySize);
            if (raised)
            {
                run.Append(word.Letters[i].Value);
                continue;
            }
            if (run.Length > 0)
            {
                put(text, run.ToString());
                run.Clear();
            }
            if (i < word.Letters.Count) text.Append(word.Letters[i].Text);
        }
    }

    private static bool IsRaisedDigit(PdfLetterInfo letter, double baseline, double bodySize) =>
        letter.Text.Length == 1 && char.IsAsciiDigit(letter.Value) && letter.IsSmall(bodySize)
        && letter.Baseline > baseline - MarkDropRatio * bodySize;

    private static int OwnerOf(IReadOnlyList<PdfWord> words, PdfMark mark)
    {
        int owner = 0;
        for (int w = 0; w < words.Count; w++)
            if (words[w].Left < mark.Left) owner = w;
        return owner;
    }
}
