namespace BookTranslator.Core.Books;

/// <summary>
/// The lines of a page with text, stacked by position (top first), and the clear gaps between them. The page zones and
/// the footnote block both ask "where does the page body end", so they read the same stack and the same gaps.
/// </summary>
internal sealed class PdfPageStack
{
    /// <summary>A gap between two baselines larger than this many line pitches sets a zone apart.</summary>
    public const double GapPitches = 1.5;

    /// <summary>The indices of the lines with text into the page's lines, top first (equal tops keep page order).</summary>
    public List<int> Order { get; }

    /// <summary>
    /// The positions <c>k</c> in <see cref="Order"/> where a clear gap starts: the baseline of entry <c>k - 1</c> is
    /// more than <see cref="GapPitches"/> line pitches above the baseline of entry <c>k</c>. Empty without a line pitch.
    /// </summary>
    public List<int> Gaps { get; }

    public PdfPageStack(IReadOnlyList<PdfLine> lines, double linePitch)
    {
        Order = Enumerable.Range(0, lines.Count)
            .Where(i => lines[i].Text.Length > 0)
            .OrderByDescending(i => lines[i].Top).ThenBy(i => i)
            .ToList();
        Gaps = linePitch > 0
            ? Enumerable.Range(1, Math.Max(0, Order.Count - 1))
                .Where(k => lines[Order[k - 1]].Baseline - lines[Order[k]].Baseline > GapPitches * linePitch)
                .ToList()
            : [];
    }
}
