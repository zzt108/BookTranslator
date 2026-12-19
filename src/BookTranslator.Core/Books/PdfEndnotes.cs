using System.Text.RegularExpressions;

namespace BookTranslator.Core.Books;

/// <summary>
/// One endnote found in a label run: its number, its text and the lines it occupies (page index and index into that
/// page's lines). <see cref="Row"/> is the position of its label in the reading order of its page.
/// </summary>
internal sealed class PdfEndnote(int page, int row, int number, string text)
{
    public int Page { get; } = page;
    public int Row { get; } = row;
    public int Number { get; } = number;
    public string Text { get; set; } = text;

    /// <summary>The lines of the note (label line, text lines, stray one-glyph lines), as (page, line index).</summary>
    public List<(int Page, int Line)> Lines { get; } = [];

    /// <summary>
    /// False for a note that stands before a label gap (note k, then k+2) without a clear vertical gap after its last
    /// line: it may contain the text of the missing note, so it stays text with its mark (spec 3.4, D4).
    /// </summary>
    public bool Linkable { get; set; } = true;

    internal int LastPage { get; set; }
    internal double LastBaseline { get; set; }
}

/// <summary>A run of endnotes with rising labels: a candidate, nothing has left its page yet.</summary>
internal sealed class PdfEndnoteRun(double labelSize, double labelLeft)
{
    /// <summary>The size of the first label line: the label size of the whole run.</summary>
    public double LabelSize { get; } = labelSize;

    /// <summary>The left edge of the first label line.</summary>
    public double LabelLeft { get; } = labelLeft;

    public List<PdfEndnote> Notes { get; } = [];

    /// <summary>True when the line is part of one of the notes of the run.</summary>
    public bool Contains(int page, int line) => Notes.Any(n => n.Lines.Contains((page, line)));
}

/// <summary>
/// The label runs of a PDF's endnotes (spec 3.3 steps 3 and 4): reading order of a page, column rejoin, label lines,
/// edges per page, the end of a run and the extent of each note. Digit labels only. Nothing is removed from a page
/// here; the pairing with the marks decides later.
/// </summary>
internal static class PdfEndnotes
{
    /// <summary>The next label of a run is at most this many numbers above the last one (a gap of up to 2).</summary>
    public const int MaxLabelStep = 3;

    /// <summary>A bare number joins a line on its baseline within this share of the line pitch.</summary>
    public const double ColumnRejoinPitchShare = 0.3;

    /// <summary>
    /// A new paragraph inside a note may start this many body sizes right of the continuation edge (a first-line indent).
    /// </summary>
    public const double ParagraphIndentMaxBodySizes = 2;

    /// <summary>A centred line is shorter than this share of the text width (the page without its two margins).</summary>
    public const double CentredMaxWidthShare = 0.85;

    /// <summary>A line without letter or digit of at most this many characters is a stray glyph.</summary>
    private const int StrayMaxChars = 2;

    /// <summary>Candidate label lines needed on a page to trust the page's label edge when no run is open.</summary>
    private const int MinCandidatesForEdge = 3;

    private static readonly Regex BareNumber = new(@"^\d{1,3}\.?$", RegexOptions.CultureInvariant);

    /// <summary>One reading-order entry of a page: a line, or a bare number rejoined with its text line(s).</summary>
    private sealed record Entry(int[] Lines, PdfLine First, string Text, int Number, double Left, double Right,
                                double Baseline, double Size, bool Bold);

    /// <summary>
    /// Finds the label runs of the book. <paramref name="pageWidths"/> holds the page widths (0 = unknown, then no line
    /// counts as centred). A page without geometry has no run.
    /// </summary>
    public static List<PdfEndnoteRun> FindRuns(IReadOnlyList<List<PdfLine>> pages, IReadOnlyList<double> pageWidths,
                                               PdfBookMetrics metrics, PdfHeadings headings, TextRules rules)
    {
        var runs = new List<PdfEndnoteRun>();
        if (metrics.BodySize <= 0 || metrics.LinePitch <= 0) return runs;
        var finder = new Finder(metrics, headings, rules);
        for (int p = 0; p < pages.Count; p++)
            finder.ScanPage(p, Entries(pages[p], metrics, headings), p < pageWidths.Count ? pageWidths[p] : 0, runs);
        return runs;
    }

    /// <summary>
    /// The reading-order row of each line of a page, in the row numbering of <see cref="PdfEndnote.Row"/> (a bare
    /// number and the text it is rejoined with share a row); -1 for an empty line. On a page with a line without
    /// geometry the row is the line index.
    /// </summary>
    public static int[] ReadingRows(List<PdfLine> lines, PdfBookMetrics metrics)
    {
        var rows = Enumerable.Range(0, lines.Count).ToArray();
        if (metrics.LinePitch <= 0) return rows;
        var entries = Entries(lines, metrics, null);
        if (entries.Count == 0) return rows;
        Array.Fill(rows, -1);
        for (int r = 0; r < entries.Count; r++)
            foreach (int l in entries[r].Lines) rows[l] = r;
        return rows;
    }

    /// <summary>
    /// The entries of a page in reading order. A bare number line (the layout analysis split a label column from its
    /// texts) is rejoined to the lines to its right on its baseline (within <see cref="ColumnRejoinPitchShare"/> of
    /// the line pitch); a bare number without such a line stays a plain entry and is no label. Without
    /// <paramref name="headings"/> no entry has a label number (the order only).
    /// </summary>
    private static List<Entry> Entries(List<PdfLine> lines, PdfBookMetrics metrics, PdfHeadings? headings)
    {
        var present = Enumerable.Range(0, lines.Count).Where(i => lines[i].Text.Length > 0).ToList();
        if (present.Any(i => !lines[i].HasGeometry)) return [];
        var ordered = PdfLineRows.InReadingOrder(present, i => lines[i], metrics.LinePitch);
        var used = new HashSet<int>();
        var entries = new List<Entry>();
        foreach (int i in ordered)
        {
            if (!used.Add(i)) continue;
            var line = lines[i];
            var members = new List<int> { i };
            if (BareNumber.IsMatch(line.Text.Trim()))
                members.AddRange(ordered.Where(j => !used.Contains(j) && !BareNumber.IsMatch(lines[j].Text.Trim())
                    && lines[j].Left > line.Left
                    && Math.Abs(lines[j].Baseline - line.Baseline) < ColumnRejoinPitchShare * metrics.LinePitch)
                    .OrderBy(j => lines[j].Left));
            foreach (int j in members) used.Add(j);
            var text = PdfStrings.Collapsed(string.Join(" ", members.Select(j => lines[j].Text)));
            entries.Add(new Entry(members.ToArray(), line, text, headings is null ? 0 : LabelNumber(text, line, headings),
                line.Left, members.Max(j => lines[j].Right), line.Baseline, line.Size, line.Bold));
        }
        return entries;
    }

    /// <summary>
    /// The number of a label line, or 0. A bold line, a heading line and a line without a digit label are no label
    /// (a bold <c>2 THE PRACTICE OF THE NIGHT</c> is a heading).
    /// </summary>
    private static int LabelNumber(string text, PdfLine line, PdfHeadings headings) =>
        !line.Bold && headings.LevelOf(line) == 0
        && PdfFootnotes.Label.Match(text) is { Success: true } m && int.TryParse(m.Groups["label"].Value, out int n)
            ? n
            : 0;

    private static double? Mode(IEnumerable<double> lefts, double tolerance)
    {
        var list = lefts.ToList();
        if (list.Count == 0) return null;
        return list.OrderByDescending(x => list.Count(y => Math.Abs(y - x) <= tolerance)).ThenBy(x => x).First();
    }

    private sealed class Finder(PdfBookMetrics metrics, PdfHeadings headings, TextRules rules)
    {
        private readonly double _pitch = metrics.LinePitch;
        private readonly double _edgeTolerance = PdfBookMetrics.EdgeToleranceRatio * metrics.BodySize;
        private readonly double _sizeTolerance = metrics.SizeTolerance;

        private PdfEndnoteRun? _run;
        private PdfEndnote? _note;

        public void ScanPage(int page, List<Entry> entries, double width, List<PdfEndnoteRun> runs)
        {
            if (entries.Count == 0) return;
            double? prev = null;              // the baseline of the last line of the open note on this page
            double? contEdge = _run is null ? null : ContinuationEdge(entries, 0, null, _run.LabelSize);
            int row = 0;
            while (row < entries.Count)
            {
                var e = entries[row];
                if (_run is null)
                {
                    if (e.Number == 1 && IsLabel(entries, e, 1, 1, null, false))
                    {
                        _run = new PdfEndnoteRun(e.Size, e.Left);
                        runs.Add(_run);
                        StartNote(page, row, e);
                        prev = e.Baseline;
                        contEdge = ContinuationEdge(entries, row + 1, e.Baseline, e.Size);
                    }
                    row++;
                    continue;
                }
                if (IsLabel(entries, e, _note!.Number + 1, _note.Number + MaxLabelStep, _run.LabelSize, true))
                {
                    // a label gap hides a note: the note before it is trusted only after a clear vertical gap
                    if (e.Number > _note.Number + 1)
                        _note.Linkable = _note.LastPage == page
                                         && _note.LastBaseline - e.Baseline > PdfPageStack.GapPitches * _pitch;
                    StartNote(page, row, e);
                    prev = e.Baseline;
                }
                else if (IsStray(e))
                {
                    AddLines(page, e);        // a line of the note that adds no text; the gap is measured from it
                    prev = e.Baseline;
                }
                else if (IsRowPiece(entries, row, prev))
                {
                    AddLines(page, e);        // the rest of the note's last printed line, split off by the layout
                    _note.Text = PdfStrings.Join(_note.Text, e.Text, rules);
                }
                else if (Continues(e, prev, contEdge, width))
                {
                    AddLines(page, e);
                    _note.Text = _note.Text.Length == 0 ? e.Text : PdfStrings.Join(_note.Text, e.Text, rules);
                    _note.LastPage = page;
                    prev = e.Baseline;
                    _note.LastBaseline = e.Baseline;
                }
                else
                {
                    _run = null;              // the first line that is neither a label nor a continuation ends it
                    _note = null;
                    continue;                 // the same line may start the next run
                }
                row++;
            }
        }

        private void StartNote(int page, int row, Entry e)
        {
            var m = PdfFootnotes.Label.Match(e.Text);
            _note = new PdfEndnote(page, row, e.Number, m.Groups["text"].Value.Trim()) { LastPage = page, LastBaseline = e.Baseline };
            AddLines(page, e);
            _run!.Notes.Add(_note);
        }

        private void AddLines(int page, Entry e) => _note!.Lines.AddRange(e.Lines.Select(l => (page, l)));

        /// <summary>
        /// A piece of the note's last line: it shares the baseline of the line before it (within the column rejoin
        /// tolerance), lies to its right, and has the run's size and no bold. The layout analysis splits a printed
        /// line at an odd glyph (an accent), and the piece stands left of the continuation edge's tolerance.
        /// </summary>
        private bool IsRowPiece(List<Entry> entries, int row, double? prev)
        {
            var e = entries[row];
            return prev is { } p && row > 0 && !e.Bold && Math.Abs(e.Size - _run!.LabelSize) <= _sizeTolerance
                   && Math.Abs(e.Baseline - p) < ColumnRejoinPitchShare * _pitch && e.Left > entries[row - 1].Left;
        }

        private static bool IsStray(Entry e) =>
            !e.Text.Any(char.IsLetterOrDigit) && e.Text.Count(c => !char.IsWhiteSpace(c)) <= StrayMaxChars;

        /// <summary>
        /// A label of the run: a digit label whose number is in range, with the run's size (any size for the first
        /// label) at the page's label edge.
        /// </summary>
        private bool IsLabel(List<Entry> entries, Entry e, int min, int max, double? size, bool runOpen)
        {
            if (e.Number < min || e.Number > max || (size is { } s && Math.Abs(e.Size - s) > _sizeTolerance))
                return false;
            return LabelEdge(entries, e.Size, runOpen) is { } edge && Math.Abs(e.Left - edge) <= _edgeTolerance;
        }

        /// <summary>
        /// The most common left edge of the label candidates of the page with this size. It is trusted with at least 3
        /// candidates, or on the page of an open run (its last notes), or when the candidates are the numbers 1…n (a
        /// whole short run on the page).
        /// </summary>
        private double? LabelEdge(List<Entry> entries, double size, bool runOpen)
        {
            var candidates = entries.Where(x => x.Number > 0 && Math.Abs(x.Size - size) <= _sizeTolerance).ToList();
            var numbers = candidates.Select(x => x.Number).Distinct().Order().ToList();
            bool trusted = runOpen || candidates.Count >= MinCandidatesForEdge
                           || numbers.SequenceEqual(Enumerable.Range(1, numbers.Count));
            return trusted ? Mode(candidates.Select(x => x.Left), _edgeTolerance) : null;
        }

        /// <summary>
        /// The most common left edge of the note lines on the page from entry <paramref name="from"/>: the entries that
        /// keep the note geometry (size, not bold, no clear gap) up to the first one that does not, without the label
        /// lines. Null when there is none (no edge test then).
        /// </summary>
        private double? ContinuationEdge(List<Entry> entries, int from, double? prevBaseline, double labelSize)
        {
            double? labelEdge = LabelEdge(entries, labelSize, true);
            var lefts = new List<double>();
            double? prev = prevBaseline;
            for (int i = from; i < entries.Count; i++)
            {
                var e = entries[i];
                if (e.Bold || Math.Abs(e.Size - labelSize) > _sizeTolerance
                    || (prev is { } p && p - e.Baseline > PdfPageStack.GapPitches * _pitch)) break;
                prev = e.Baseline;
                bool isLabel = e.Number > 0 && labelEdge is { } le && Math.Abs(e.Left - le) <= _edgeTolerance;
                if (!isLabel && !IsStray(e)) lefts.Add(e.Left);
            }
            return Mode(lefts, _edgeTolerance);
        }

        /// <summary>
        /// A line continues the open note while it keeps the note geometry: size within the book's size jitter, the
        /// continuation edge of the page (or a paragraph indent right of it), no vertical gap over 1.5 line pitches to the line before, not bold, no
        /// heading, not centred.
        /// </summary>
        private bool Continues(Entry e, double? prev, double? contEdge, double pageWidth)
        {
            if (e.Bold || headings.LevelOf(e.First) != 0 || Math.Abs(e.Size - _run!.LabelSize) > _sizeTolerance)
                return false;
            if (contEdge is { } edge && Math.Abs(e.Left - edge) > _edgeTolerance
                && !(e.Left > edge && e.Left - edge <= ParagraphIndentMaxBodySizes * metrics.BodySize))
                return false;
            if (prev is { } p && p - e.Baseline > PdfPageStack.GapPitches * _pitch) return false;
            double reference = contEdge ?? _run.LabelLeft;
            // centred: equal margins and clearly shorter than a text line (a full-width line with a first-line indent
            // has equal margins too)
            bool centred = pageWidth > 0 && Math.Abs((e.Left + e.Right) / 2 - pageWidth / 2) <= _edgeTolerance
                           && e.Left > reference + _edgeTolerance
                           && e.Right - e.Left < CentredMaxWidthShare * (pageWidth - 2 * reference);
            return !centred;
        }
    }
}
