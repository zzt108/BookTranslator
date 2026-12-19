namespace BookTranslator.Core.Books;

/// <summary>
/// The endnote half of the mark search of one page (spec 3.2): asked for a digit label after the page notes had no
/// note for it; returns the key of the endnote or null.
/// </summary>
internal interface IEndnotePairing
{
    /// <summary>The key of the endnote for the mark <paramref name="label"/> on line <paramref name="line"/>.</summary>
    string? Pair(int line, string label);
}

/// <summary>
/// The endnote step of a book (spec 3.3-3.7): finds the label runs and the mark groups, pairs them, hands the
/// pairing to <see cref="PdfFootnoteMarks.Link"/> page by page, then takes the linked notes (and the heading lines
/// above a fully linked run) off their pages. Everything not linked stays text.
/// </summary>
internal sealed class PdfEndnoteLinking
{
    private readonly List<PdfEndnotePair> _pairs;
    private readonly HashSet<string> _used = new(StringComparer.Ordinal);
    private readonly Dictionary<(int Page, int Line, int Number), string> _keys = new();
    private readonly Dictionary<(int Page, int Line, int Number), PdfEndnote> _notes = new();
    private readonly Dictionary<(int Page, int Line, int Number), string> _usedBySlot = new();
    private readonly PdfHeadings _headings;
    private readonly PdfBookMetrics _metrics;
    private readonly IReadOnlyList<int> _pageNumbers;

    private PdfEndnoteLinking(List<PdfEndnotePair> pairs, PdfHeadings headings, PdfBookMetrics metrics,
                              IReadOnlyList<int> pageNumbers)
    {
        _pairs = pairs;
        _headings = headings;
        _metrics = metrics;
        _pageNumbers = pageNumbers;
        var counts = new Dictionary<(int Page, string Label), int>();
        foreach (var pair in pairs)
            foreach (var (mark, note) in pair.Links())
            {
                var label = note.Number.ToString();
                var slot = (pageNumbers[note.Page], label);
                counts[slot] = counts.GetValueOrDefault(slot) + 1;
                _keys[(mark.Page, mark.Line, mark.Number)] = $"e{slot.Item1}:{label}:{counts[slot]}";
                _notes[(mark.Page, mark.Line, mark.Number)] = note;
            }
    }

    /// <summary>
    /// Finds the runs and groups of the book and pairs them. <paramref name="pages"/> are the pages after the page
    /// footnotes were taken off; <paramref name="pageNotes"/> holds the page notes per page index.
    /// </summary>
    public static PdfEndnoteLinking Build(IReadOnlyList<List<PdfLine>> pages, IReadOnlyList<double> pageWidths,
                                          IReadOnlyList<int> pageNumbers,
                                          IReadOnlyList<IReadOnlyList<PdfNote>> pageNotes, PdfBookMetrics metrics,
                                          PdfHeadings headings, TextRules rules)
    {
        var runs = PdfEndnotes.FindRuns(pages, pageWidths, metrics, headings, rules);
        var groups = PdfFootnoteMarks.PreScan(pages, pageNotes, metrics, runs);
        return new PdfEndnoteLinking(PdfEndnotePairs.Pair(groups, runs), headings, metrics, pageNumbers);
    }

    /// <summary>The pairing for page index <paramref name="page"/>.</summary>
    public IEndnotePairing ForPage(int page) => new PagePairing(this, page);

    private sealed class PagePairing(PdfEndnoteLinking owner, int page) : IEndnotePairing
    {
        public string? Pair(int line, string label)
        {
            if (!label.All(char.IsAsciiDigit) || !int.TryParse(label, out int number)) return null;
            if (!owner._keys.Remove((page, line, number), out var key)) return null;
            owner._used.Add(key);
            owner._usedBySlot[(page, line, number)] = key;
            return key;
        }
    }

    /// <summary>
    /// The linked endnotes as notes of their own (key <c>e{page}:{label}:{k}</c>), the note lines taken off
    /// <paramref name="pages"/> and, for a run whose notes are all linked, the heading lines right above its first
    /// note (Q2). A note without a mark stays text. Returns the notes.
    /// </summary>
    public List<PdfNote> Finish(List<List<PdfLine>> pages)
    {
        var notes = new List<PdfNote>();
        var remove = new HashSet<(int Page, int Line)>();
        var linkedNotes = new HashSet<PdfEndnote>();
        foreach (var (slot, key) in _usedBySlot)
        {
            var note = _notes[slot];
            linkedNotes.Add(note);
            var label = note.Number.ToString();
            int k = int.Parse(key[(key.LastIndexOf(':') + 1)..]);
            notes.Add(new PdfNote(_pageNumbers[note.Page], label, k, note.Text, "e"));
            remove.UnionWith(note.Lines);
        }
        foreach (var pair in _pairs.Where(p => p.Accepted && p.Run.Notes.All(linkedNotes.Contains)))
            remove.UnionWith(HeadingLinesAbove(pages, pair.Run.Notes[0]));
        foreach (var group in remove.GroupBy(r => r.Page))
            foreach (int line in group.Select(r => r.Line).OrderDescending()) pages[group.Key].RemoveAt(line);
        return notes.OrderBy(n => n.Page).ThenBy(n => n.Key, StringComparer.Ordinal).ToList();
    }

    /// <summary>
    /// The heading lines (no other text between) immediately above the first note of a run on its page, in reading
    /// order.
    /// </summary>
    private IEnumerable<(int Page, int Line)> HeadingLinesAbove(IReadOnlyList<List<PdfLine>> pages, PdfEndnote first)
    {
        var lines = pages[first.Page];
        var rows = PdfEndnotes.ReadingRows(lines, _metrics);
        var above = Enumerable.Range(0, lines.Count)
            .Where(i => rows[i] >= 0 && rows[i] < first.Row)
            .OrderByDescending(i => rows[i]);
        foreach (int i in above)
        {
            if (_headings.LevelOf(lines[i]) == 0) yield break;
            yield return (first.Page, i);
        }
    }

    /// <summary>The number of endnotes in the accepted runs.</summary>
    public int NoteCount => _pairs.Where(p => p.Accepted).Sum(p => p.Run.Notes.Count);

    /// <summary>The number of endnotes a mark in the text refers to.</summary>
    public int LinkedCount => _used.Count;

    /// <summary>The rejected pairs, each with its fit.</summary>
    public IReadOnlyList<string> Rejections =>
        _pairs.Where(p => !p.Accepted).Select(p => $"rejected {Percent(p.MarkFit)}/{Percent(p.NoteFit)}").ToList();

    private static string Percent(double share) => $"{Math.Round(share * 100):0}%";

    /// <summary>True when an endnote pair was accepted or rejected (then the read note says so).</summary>
    public bool Any => _pairs.Count > 0;

    /// <summary>The part of the read note on the endnotes, or null when no pair was tested.</summary>
    public string? Report()
    {
        if (!Any) return null;
        var text = $"endnotes: {NoteCount} notes, {LinkedCount} linked, {Rejections.Count} pairs rejected";
        return Rejections.Count == 0 ? text : $"{text} ({string.Join(", ", Rejections)})";
    }
}
