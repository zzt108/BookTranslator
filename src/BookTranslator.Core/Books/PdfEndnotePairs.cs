namespace BookTranslator.Core.Books;

/// <summary>
/// A digit mark of the endnote pre-scan: page index, line index, reading-order row of its line (as
/// <see cref="PdfEndnote.Row"/>) and number. A duplicate repeats a number already in its group: it stays printed.
/// </summary>
internal sealed record PdfEndnoteMark(int Page, int Line, int Row, int Number, bool Duplicate);

/// <summary>A group of marks: the marks from one restart to the next, in reading order (spec 3.5).</summary>
internal sealed class PdfEndnoteGroup
{
    public List<PdfEndnoteMark> Marks { get; } = [];

    public PdfEndnoteMark Last => Marks[^1];

    /// <summary>
    /// True when <paramref name="number"/> starts a new group after <paramref name="previous"/>: a number of at most 2
    /// after one larger than 2, or a <c>1</c> after any mark (a chapter starts with note 1). Any other fall stays inside
    /// the group.
    /// </summary>
    public static bool Restarts(int number, int? previous) =>
        previous is not { } p || (number <= 2 && p > 2) || number == 1;

    /// <summary>The distinct numbers of the group (a duplicate counts once).</summary>
    public HashSet<int> Numbers() => Marks.Select(m => m.Number).ToHashSet();
}

/// <summary>
/// A tested pair of a group and a run: the share of the group's numbers with a note (<see cref="MarkFit"/>) and of the
/// run's notes with a mark (<see cref="NoteFit"/>). Only an accepted pair links.
/// </summary>
internal sealed record PdfEndnotePair(PdfEndnoteGroup Group, PdfEndnoteRun Run, double MarkFit, double NoteFit,
                                      bool Accepted)
{
    /// <summary>
    /// The links of an accepted pair: the first mark of each number with the note of that number, when the note is
    /// linkable. A duplicate mark, a mark without a note and the mark of a not linkable note stay printed.
    /// </summary>
    public List<(PdfEndnoteMark Mark, PdfEndnote Note)> Links()
    {
        if (!Accepted) return [];
        var notes = Run.Notes.ToDictionary(n => n.Number);
        return Group.Marks
            .Where(m => !m.Duplicate && notes.TryGetValue(m.Number, out var n) && n.Linkable)
            .Select(m => (m, notes[m.Number]))
            .ToList();
    }
}

/// <summary>
/// The pairing of mark groups and label runs (spec 3.6): one to one and in order. A group takes the nearest run that
/// starts after its last mark in reading order (the same page counts) and fits; a run that does not fit is skipped,
/// not used up.
/// </summary>
internal static class PdfEndnotePairs
{
    /// <summary>The share of marks with a note and of notes with a mark a pair needs, both ways.</summary>
    public const double MinFit = 0.8;

    /// <summary>
    /// A pair with fewer marks or notes is small: it is accepted only after a pair of this size or more was accepted,
    /// and only for a run that starts within <see cref="SmallPairPageReach"/> of the end of the previous accepted run
    /// (D2).
    /// </summary>
    public const int MinLargeSize = 5;

    /// <summary>The pages a small pair's run may start after the end of the previous accepted run.</summary>
    public const int SmallPairPageReach = 1;

    /// <summary>
    /// The pairs of the book: each accepted pair, and for a group without one the test of its nearest following run
    /// (rejected), if it had any.
    /// </summary>
    public static List<PdfEndnotePair> Pair(IReadOnlyList<PdfEndnoteGroup> groups, IReadOnlyList<PdfEndnoteRun> runs)
    {
        var pairs = new List<PdfEndnotePair>();
        int next = 0;                         // runs before it are used up or lie before an earlier group's pair
        PdfEndnoteRun? previous = null;
        bool largeAccepted = false;
        foreach (var group in groups.Where(g => g.Marks.Count > 0))
        {
            var numbers = group.Numbers();
            PdfEndnotePair? rejected = null;
            for (int r = next; r < runs.Count; r++)
            {
                var run = runs[r];
                if (run.Notes.Count == 0 || !StartsAfter(run, group.Last)) continue;
                int matched = run.Notes.Count(n => numbers.Contains(n.Number));
                double markFit = (double)matched / numbers.Count, noteFit = (double)matched / run.Notes.Count;
                bool small = Math.Min(numbers.Count, run.Notes.Count) < MinLargeSize;
                bool fits = markFit >= MinFit && noteFit >= MinFit
                            && (!small || (largeAccepted && previous is not null
                                           && run.Notes[0].Page - EndPage(previous) <= SmallPairPageReach));
                if (!fits)
                {
                    rejected ??= new PdfEndnotePair(group, run, markFit, noteFit, false);
                    continue;
                }
                pairs.Add(new PdfEndnotePair(group, run, markFit, noteFit, true));
                next = r + 1;
                previous = run;
                largeAccepted |= !small;
                rejected = null;
                break;
            }
            if (rejected is not null) pairs.Add(rejected);
        }
        return pairs;
    }

    /// <summary>True when the run's first note comes after the mark in reading order.</summary>
    private static bool StartsAfter(PdfEndnoteRun run, PdfEndnoteMark mark)
    {
        var first = run.Notes[0];
        return first.Page > mark.Page || (first.Page == mark.Page && first.Row > mark.Row);
    }

    private static int EndPage(PdfEndnoteRun run) => run.Notes.SelectMany(n => n.Lines).Max(l => l.Page);
}
