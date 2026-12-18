namespace BookTranslator.Core.Books;

/// <summary>
/// Which short lines get a heading level (spec 3.5). In a book with size headings, a short line without a sentence end
/// (the short-line guess of <c>SplitPage</c>) is a heading below them only when it stands like one: it is not clearly
/// smaller than the body text, it has its row to itself and no line next to it is such a short line too. A table, a
/// caption, a list of names, a colophon or an attribution fails one of these; such a line stays a paragraph of its own
/// without a level, as in a book without size headings.
/// </summary>
internal static class PdfBodyHeadings
{
    /// <summary>
    /// True when short line <paramref name="index"/> of the page gets the body heading level.
    /// <paramref name="isShortLine"/> says whether a line of the page is a short line without a sentence end.
    /// </summary>
    public static bool HasLevel(IReadOnlyList<PdfLine> lines, int index, Func<PdfLine, bool> isShortLine,
                                PdfBookMetrics metrics)
    {
        var line = lines[index];
        if (!line.HasGeometry || IsClearlySmaller(line, metrics)) return false;
        if (PdfLineRows.HasRowNeighbour(lines, index, metrics.LinePitch)) return false;
        var before = Neighbour(lines, index, -1);
        var after = Neighbour(lines, index, +1);
        return !(before != null && isShortLine(before)) && !(after != null && isShortLine(after));
    }

    /// <summary>
    /// Smaller than the body text by more than the book's own size wobble (<see cref="PdfHeadings.ClusterWidth"/>):
    /// a heading is never set smaller than the text it heads.
    /// </summary>
    private static bool IsClearlySmaller(PdfLine line, PdfBookMetrics metrics) =>
        line.Size < metrics.BodySize - PdfHeadings.ClusterWidth(metrics.BodySize, metrics.SizeJitter);

    /// <summary>The nearest non-empty line before (<paramref name="step"/> -1) or after (+1); null at the page edge.</summary>
    private static PdfLine? Neighbour(IReadOnlyList<PdfLine> lines, int index, int step)
    {
        for (int k = index + step; k >= 0 && k < lines.Count; k += step)
            if (lines[k].Text.Length > 0) return lines[k];
        return null;
    }
}
