namespace BookTranslator.Core.Books;

/// <summary>
/// The size headings of a PDF (spec 3.5): a line clearly larger than the body text is a heading line; the sizes found
/// are clustered into levels. A drop cap is no heading: it is joined to the line beside it first. A layout without
/// geometry has no size headings.
/// </summary>
internal sealed class PdfHeadings
{
    /// <summary>A line is a heading line when its size is larger than this multiple of the body size.</summary>
    public const double HeadingSizeRatio = 1.2;

    /// <summary>
    /// The smallest cluster width, as a share of the body size: heading sizes this close are one level even in a PDF
    /// without size jitter (spec 3.5). A book whose <see cref="PdfBookMetrics.SizeJitter"/> is larger uses that.
    /// </summary>
    public const double MinClusterWidthRatio = 0.1;

    /// <summary>A drop cap is at least this multiple of the body size.</summary>
    public const double DropCapSizeRatio = 2.0;

    /// <summary>A drop cap has at most this many letters.</summary>
    public const int DropCapMaxLetters = 2;

    /// <summary>How many lines after a drop cap are searched for the line it stands beside.</summary>
    private const int DropCapLookahead = 3;

    private const double Epsilon = 1e-6;

    private readonly double _bodySize;
    private readonly List<(double Min, double Max, int Level)> _clusters;

    /// <summary>The level of a body-size heading: the lowest size level + 1; 0 when the book has no size headings.</summary>
    public int BodyHeadingLevel { get; }

    private PdfHeadings(double bodySize, List<(double Min, double Max, int Level)> clusters)
    {
        _bodySize = bodySize;
        _clusters = clusters;
        BodyHeadingLevel = clusters.Count == 0 ? 0 : clusters.Max(c => c.Level) + 1;
    }

    /// <summary>
    /// Clusters the sizes of the heading lines of all pages into levels (largest size = level 1). Sizes at most
    /// <see cref="ClusterWidth"/> apart are one cluster.
    /// </summary>
    public static PdfHeadings Find(IReadOnlyList<List<PdfLine>> pages, double bodySize, double sizeJitter)
    {
        double width = ClusterWidth(bodySize, sizeJitter);
        var found = new List<(double Size, int Page)>();
        if (bodySize > 0)
            for (int i = 0; i < pages.Count; i++)
                found.AddRange(pages[i].Where(l => IsHeadingSize(l, bodySize)).Select(l => (l.Size, i)));

        // sizes from the largest down; a size within the cluster width of the one before joins its cluster
        var clusters = new List<(double Max, double Min, HashSet<int> Pages)>();
        foreach (var (size, page) in found.OrderByDescending(f => f.Size))
        {
            if (clusters.Count > 0 && clusters[^1].Min - size <= width + Epsilon)
            {
                clusters[^1] = (clusters[^1].Max, size, clusters[^1].Pages);
                clusters[^1].Pages.Add(page);
            }
            else clusters.Add((size, size, [page]));
        }

        // clusters on two pages or more are levels 1, 2, …; one-page clusters (a title page) get the lowest level + 1;
        // without any multi-page cluster, every cluster is a level from the largest down
        var multi = clusters.Where(c => c.Pages.Count >= 2).ToList();
        var levels = new List<(double, double, int)>();
        for (int i = 0; i < clusters.Count; i++)
        {
            var c = clusters[i];
            int level = multi.Count == 0 ? i + 1 : c.Pages.Count >= 2 ? multi.IndexOf(c) + 1 : multi.Count + 1;
            levels.Add((c.Min, c.Max, level));
        }
        return new PdfHeadings(bodySize, levels);
    }

    /// <summary>
    /// The width of a size cluster, in points of this book: the book's size jitter (how much one printed size wobbles in
    /// the extraction), but at least <see cref="MinClusterWidthRatio"/> × body size.
    /// </summary>
    public static double ClusterWidth(double bodySize, double sizeJitter) =>
        Math.Max(sizeJitter, MinClusterWidthRatio * bodySize);

    /// <summary>The heading level of a line by its size; 0 for a line that is not a heading by size.</summary>
    public int LevelOf(PdfLine line)
    {
        if (!IsHeadingSize(line, _bodySize)) return 0;
        foreach (var (min, max, level) in _clusters)
            if (line.Size >= min - Epsilon && line.Size <= max + Epsilon) return level;
        return 0;
    }

    /// <summary>
    /// Joins each drop cap — one or two letters of at least <see cref="DropCapSizeRatio"/> × body size whose vertical
    /// span overlaps a body line after it — to the start of that line without a space; the cap line goes. The joined
    /// line starts where the cap starts, and so do the lines that wrap around the rest of the cap (so the indent rule
    /// does not read them as paragraph starts).
    /// </summary>
    public static List<PdfLine> JoinDropCaps(List<PdfLine> lines, double bodySize)
    {
        if (bodySize <= 0 || !lines.Any(l => IsDropCap(l, bodySize))) return lines;
        var result = lines.ToList();
        for (int i = 0; i < result.Count; i++)
        {
            var cap = result[i];
            if (!IsDropCap(cap, bodySize)) continue;
            int host = Enumerable.Range(i + 1, Math.Min(DropCapLookahead, result.Count - i - 1))
                .Where(k => IsBeside(cap, result[k], bodySize))
                .DefaultIfEmpty(-1)
                .First();
            if (host < 0) continue;
            result[host] = result[host] with
            {
                Text = cap.Text.Trim() + result[host].Text,
                Left = Math.Min(cap.Left, result[host].Left)
            };
            // the lines that wrap around the rest of the cap are indented by it, not by a paragraph start
            for (int k = host + 1; k < result.Count && IsBeside(cap, result[k], bodySize); k++)
                result[k] = result[k] with { Left = Math.Min(cap.Left, result[k].Left) };
            result.RemoveAt(i);
            i--;
        }
        return result;
    }

    private static bool IsHeadingSize(PdfLine line, double bodySize) =>
        line.HasGeometry && bodySize > 0 && line.Size > HeadingSizeRatio * bodySize;

    private static bool IsDropCap(PdfLine line, double bodySize)
    {
        int letters = line.Text.Count(c => !char.IsWhiteSpace(c));
        return line.HasGeometry && letters is >= 1 and <= DropCapMaxLetters && line.Size >= DropCapSizeRatio * bodySize;
    }

    private static bool IsBeside(PdfLine cap, PdfLine line, double bodySize) =>
        line.HasGeometry && !IsDropCap(line, bodySize) && !IsHeadingSize(line, bodySize)
        && cap.Bottom < line.Top && cap.Top > line.Bottom;
}
