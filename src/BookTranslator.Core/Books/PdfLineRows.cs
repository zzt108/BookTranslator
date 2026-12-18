namespace BookTranslator.Core.Books;

/// <summary>
/// Rows of a page (spec 3.5): lines whose baselines stand closer than a fraction of the line pitch share one row, side
/// by side (table cells, a caption beside a figure, an attribution beside the last line of a quote). Lines without
/// geometry share no row.
/// </summary>
internal static class PdfLineRows
{
    /// <summary>
    /// Two lines share a row when their baselines are less than this share of the book's line pitch apart. Half a
    /// pitch: the next line of running text stands a whole pitch lower, OCR baseline wobble stays well below half.
    /// </summary>
    public const double SameRowPitchShare = 0.5;

    /// <summary>True when <paramref name="a"/> and <paramref name="b"/> stand in one row.</summary>
    public static bool ShareRow(PdfLine a, PdfLine b, double linePitch) =>
        a.HasGeometry && b.HasGeometry && linePitch > 0
        && Math.Abs(a.Baseline - b.Baseline) < SameRowPitchShare * linePitch;

    /// <summary>True when another non-empty line of the page shares the row of line <paramref name="index"/>.</summary>
    public static bool HasRowNeighbour(IReadOnlyList<PdfLine> lines, int index, double linePitch)
    {
        for (int k = 0; k < lines.Count; k++)
            if (k != index && lines[k].Text.Length > 0 && ShareRow(lines[index], lines[k], linePitch)) return true;
        return false;
    }

    /// <summary>
    /// The lines in reading order of the page: rows from the top down, each row from left to right. The layout
    /// analysis can misorder the lines of a title printed over several rows; this puts them back. A line opens a new
    /// row unless it shares the row of the first line of the row before (<see cref="ShareRow"/>). Lines without
    /// geometry keep their order.
    /// </summary>
    public static List<T> InReadingOrder<T>(IReadOnlyList<T> items, Func<T, PdfLine> line, double linePitch)
    {
        if (items.Any(i => !line(i).HasGeometry) || linePitch <= 0) return items.ToList();
        var rows = new List<List<T>>();
        foreach (var item in items.OrderByDescending(i => line(i).Baseline))
        {
            if (rows.Count > 0 && ShareRow(line(rows[^1][0]), line(item), linePitch)) rows[^1].Add(item);
            else rows.Add([item]);
        }
        return rows.SelectMany(r => r.OrderBy(i => line(i).Left)).ToList();
    }
}
