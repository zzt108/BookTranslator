using System.Text.RegularExpressions;

namespace BookTranslator.Core.Books;

/// <summary>A footnote of a PDF page: <c>p{page}:{label}:{k}</c> for the k-th note with that label on the page.</summary>
internal sealed class PdfNote(int page, string label, int index, string text)
{
    public int Page { get; } = page;
    public string Label { get; } = label;
    public string Key { get; } = $"p{page}:{label}:{index}";
    public string Text { get; set; } = text;
}

/// <summary>
/// The footnotes of a PDF (spec 3.4 step 3, 3.6): raised marks on lines of their own are attached to their body line,
/// the footnote block at the bottom of a page leaves the body and becomes notes. A page without geometry has no
/// footnotes.
/// </summary>
internal static class PdfFootnotes
{
    /// <summary>A raised mark's letters are smaller than this share of the body size.</summary>
    public const double MarkSizeRatio = 0.75;

    /// <summary>A footnote line is smaller than this share of the body size.</summary>
    public const double FootnoteSizeRatio = 0.85;

    private static readonly Regex Label = new(
        @"^(?:(?<label>\*\*|\*|†|‡)\s*(?=\S)|(?<label>\d{1,3})(?:\.\s*|\s+))(?<text>\S.*)$",
        RegexOptions.CultureInvariant | RegexOptions.Singleline);

    /// <summary>
    /// Removes the raised-mark lines of a page — letters all smaller than <see cref="MarkSizeRatio"/> of the body
    /// size, digits or <c>*†‡</c> only — and attaches each to the line it overlaps vertically, at its left edge. A mark
    /// follows text: a raised line at or left of the start of a line (a note's own label) is no mark and stays.
    /// </summary>
    public static List<PdfLine> DetachMarks(List<PdfLine> lines, PdfBookMetrics metrics)
    {
        if (metrics.BodySize <= 0 || !lines.Any(l => l.HasGeometry)) return lines;
        var result = lines.ToList();
        foreach (var mark in lines.Where(l => IsMarkLine(l, metrics.BodySize)))
        {
            int target = result
                .Select((line, i) => (Line: line, Index: i))
                .Where(t => !ReferenceEquals(t.Line, mark) && t.Line.HasGeometry && !IsMarkLine(t.Line, metrics.BodySize)
                            && mark.Bottom < t.Line.Top && mark.Top > t.Line.Bottom && t.Line.Baseline < mark.Baseline
                            && mark.Left > t.Line.Left && mark.Left <= t.Line.Right + metrics.BodySize)
                .OrderByDescending(t => t.Line.Baseline)
                .Select(t => t.Index)
                .DefaultIfEmpty(-1)
                .First();
            if (target < 0) continue;
            var host = result[target];
            result[target] = host with
            {
                // two marks on one host line can come as one raised line of two words
                Marks = host.Marks.Concat(mark.Words.Select(w => new PdfMark(w.Text.Trim(), w.Left)))
                    .OrderBy(m => m.Left).ToList()
            };
            result.RemoveAt(result.FindIndex(l => ReferenceEquals(l, mark)));
        }
        return result;
    }

    private static bool IsMarkLine(PdfLine line, double bodySize)
    {
        var letters = line.Words.SelectMany(w => w.Letters).Where(l => !char.IsWhiteSpace(l.Value)).ToList();
        return line.HasGeometry && letters.Count > 0
            && letters.All(l => l.Size > 0 && l.Size < MarkSizeRatio * bodySize && IsMarkChar(l.Value));
    }

    private static bool IsMarkChar(char c) => char.IsAsciiDigit(c) || c is '*' or '†' or '‡';

    /// <summary>
    /// Takes the footnote block off the bottom of every page, in place, and returns the notes in page order. The block
    /// is the lines below the page's last clear gap, all smaller than <see cref="FootnoteSizeRatio"/> of the body
    /// size, whose first line starts with a label; without a label it continues the last note of the page before
    /// when that page ended with a note that does not end a sentence (or ends hyphenated). Each label line starts a
    /// note; the other lines are joined to it.
    /// </summary>
    public static List<PdfNote> SplitNotes(List<List<PdfLine>> pages, IReadOnlyList<int> pageNumbers,
                                           PdfBookMetrics metrics, TextRules rules)
    {
        var notes = new List<PdfNote>();
        PdfNote? open = null;   // the unfinished last note of the page before with text
        for (int p = 0; p < pages.Count; p++)
        {
            var lines = pages[p];
            if (!lines.Any(l => l.Text.Length > 0)) continue;
            var block = Block(lines, metrics);
            if (block.Count == 0 || (!Label.IsMatch(lines[block[0]].Text) && open is null))
            {
                open = null;
                continue;
            }

            var counts = new Dictionary<string, int>();
            PdfNote? current = open;
            foreach (int i in block)
            {
                var text = PdfBookReader.Collapsed(lines[i].Text);
                if (Label.Match(text) is { Success: true } m)
                {
                    var label = m.Groups["label"].Value;
                    counts[label] = counts.GetValueOrDefault(label) + 1;
                    current = new PdfNote(pageNumbers[p], label, counts[label], m.Groups["text"].Value.Trim());
                    notes.Add(current);
                }
                else current!.Text = current.Text.Length == 0 ? text : PdfBookReader.Join(current.Text, text, rules);
            }
            foreach (int i in block.OrderDescending()) lines.RemoveAt(i);
            open = current is not null && (!rules.EndsSentence(current.Text) || PdfBookReader.EndsHyphenated(current.Text))
                ? current
                : null;
        }
        return notes;
    }

    /// <summary>
    /// The candidate footnote block of a page, as indices into <paramref name="lines"/> from the top down: the lines
    /// below the last clear gap when all of them are small; else none.
    /// </summary>
    private static List<int> Block(List<PdfLine> lines, PdfBookMetrics metrics)
    {
        if (metrics.BodySize <= 0 || metrics.LinePitch <= 0 || !lines.Any(l => l.HasGeometry)) return [];
        var stack = Enumerable.Range(0, lines.Count)
            .Where(i => lines[i].Text.Length > 0)
            .OrderByDescending(i => lines[i].Top).ThenBy(i => i)
            .ToList();
        int gap = Enumerable.Range(1, Math.Max(0, stack.Count - 1))
            .LastOrDefault(k => lines[stack[k - 1]].Baseline - lines[stack[k]].Baseline
                                > PdfPageZones.GapPitches * metrics.LinePitch);
        if (gap == 0) return [];
        var block = stack.Skip(gap).ToList();
        return block.All(i => lines[i].HasGeometry && lines[i].Size > 0
                              && lines[i].Size < FootnoteSizeRatio * metrics.BodySize)
            ? block
            : [];
    }
}
