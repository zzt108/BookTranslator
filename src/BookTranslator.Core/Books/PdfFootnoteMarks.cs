using System.Text;
using System.Text.RegularExpressions;

namespace BookTranslator.Core.Books;

/// <summary>
/// The footnote marks in the body lines of a PDF page (spec 3.6): a clearly smaller raised digit run inside a word (or a superior figure, whatever its font size), a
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
                            ISet<string> linked) => Link(lines, pageNotes, metrics, linked, null);

    /// <summary>
    /// As the 4-argument <see cref="Link(List{PdfLine}, IReadOnlyList{PdfNote}, PdfBookMetrics, ISet{string})"/>; a
    /// mark the page notes have no note for is offered to <paramref name="endnotes"/> (the endnote pairing of the
    /// page). Its keys are not added to <paramref name="linked"/>: that set counts the page notes only.
    /// </summary>
    public static void Link(List<PdfLine> lines, IReadOnlyList<PdfNote> pageNotes, PdfBookMetrics metrics,
                            ISet<string> linked, IEndnotePairing? endnotes)
    {
        if (metrics.BodySize <= 0) return;
        var pageNote = PageNotePairing(pageNotes);
        int current = 0;
        string? Pair(string label)
        {
            var key = pageNote(label);
            if (key is not null)
            {
                linked.Add(key);
                return key;
            }
            return endnotes?.Pair(current, label);
        }

        for (int i = 0; i < lines.Count; i++)
        {
            current = i;
            if (lines[i].HasGeometry && Marked(lines[i], metrics.BodySize, Pair) is { } marked) lines[i] = marked;
        }
    }

    /// <summary>
    /// The endnote pre-scan (spec 3.5): a dry run of the mark search over the whole book that changes no line. It
    /// keeps the digit marks in reading order and groups them (<see cref="PdfEndnoteGroup.Restarts"/>); the marks of
    /// the page notes (the same pairing as <see cref="Link"/>) and the lines inside a candidate run are left out.
    /// <paramref name="pageNotes"/> holds the page notes per page index.
    /// </summary>
    public static List<PdfEndnoteGroup> PreScan(IReadOnlyList<List<PdfLine>> pages,
                                                IReadOnlyList<IReadOnlyList<PdfNote>> pageNotes,
                                                PdfBookMetrics metrics, IReadOnlyList<PdfEndnoteRun> runs)
    {
        var groups = new List<PdfEndnoteGroup>();
        if (metrics.BodySize <= 0) return groups;
        var inRun = runs.SelectMany(r => r.Notes).SelectMany(n => n.Lines).ToHashSet();
        int? previous = null;
        for (int p = 0; p < pages.Count; p++)
        {
            var lines = pages[p];
            var pageNote = PageNotePairing(p < pageNotes.Count ? pageNotes[p] : []);
            var found = new List<string>?[lines.Count];
            for (int i = 0; i < lines.Count; i++)
            {
                if (!lines[i].HasGeometry) continue;
                var labels = found[i] = [];
                Marked(lines[i], metrics.BodySize, label =>
                {
                    if (pageNote(label) is null) labels.Add(label);
                    return null;
                });
            }

            var rows = PdfEndnotes.ReadingRows(lines, metrics);
            var order = Enumerable.Range(0, lines.Count)
                .Where(i => found[i] is { Count: > 0 } && !inRun.Contains((p, i)))
                .OrderBy(i => rows[i]).ThenBy(i => i);
            foreach (int i in order)
                foreach (var label in found[i]!)
                {
                    if (!label.All(char.IsAsciiDigit) || !int.TryParse(label, out int number) || number <= 0) continue;
                    if (PdfEndnoteGroup.Restarts(number, previous)) groups.Add(new PdfEndnoteGroup());
                    var group = groups[^1];
                    group.Marks.Add(new PdfEndnoteMark(p, i, rows[i], number, group.Marks.Any(m => m.Number == number)));
                    previous = number;
                }
        }
        return groups;
    }

    /// <summary>
    /// The page-note pairing of a page: the k-th mark of a label pairs with the k-th note of that label; returns the
    /// note's key, or null when the page has no such note.
    /// </summary>
    private static Func<string, string?> PageNotePairing(IReadOnlyList<PdfNote> pageNotes)
    {
        var counts = new Dictionary<string, int>();
        return label =>
        {
            counts[label] = counts.GetValueOrDefault(label) + 1;
            return pageNotes.Where(n => n.Label == label).Skip(counts[label] - 1).FirstOrDefault()?.Key;
        };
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
        letter.Text.Length == 1 && char.IsAsciiDigit(letter.Value)
        && ((letter.IsSmall(bodySize) && letter.Baseline > baseline - MarkDropRatio * bodySize)
            || letter.IsSuperiorFigure);

    private static int OwnerOf(IReadOnlyList<PdfWord> words, PdfMark mark)
    {
        int owner = 0;
        for (int w = 0; w < words.Count; w++)
            if (words[w].Left < mark.Left) owner = w;
        return owner;
    }
}
