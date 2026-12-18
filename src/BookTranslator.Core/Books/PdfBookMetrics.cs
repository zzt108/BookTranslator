namespace BookTranslator.Core.Books;

/// <summary>
/// Book-wide measures of a PDF layout: the body size, its size jitter, the line pitch and, per page, the steady left
/// edge of the body lines. Pages and lines without geometry (page fallback) are ignored. Every measure scales with the
/// book: no threshold is a fixed number of points (spec 3.3).
/// </summary>
public sealed class PdfBookMetrics
{
    /// <summary>The width of a size bin, as a share of the book's median letter size (0.5 pt at 12 pt).</summary>
    public const double SizeBinRatio = 1.0 / 24;

    /// <summary>
    /// How far from the steady left edge a body line still stands at that edge, as a share of the body size (2 pt at a
    /// 12 pt body). Used for the steady edge of a page and for the line after an indent (spec 3.7).
    /// </summary>
    public const double EdgeToleranceRatio = 1.0 / 6;

    /// <summary>A line is a heading line when its size is larger than this multiple of the body size.</summary>
    public const double HeadingSizeRatio = 1.2;

    /// <summary>
    /// The smallest size tolerance, as a share of the body size: sizes this close are one size even in a PDF without
    /// size jitter (spec 3.5). A book whose <see cref="SizeJitter"/> is larger uses that.
    /// </summary>
    public const double MinClusterWidthRatio = 0.1;

    /// <summary>The share of the body lines of a page that must stand at the steady edge.</summary>
    private const double SteadyShare = 0.8;

    /// <summary>The central share of the letter sizes near the body size whose spread is the size jitter.</summary>
    private const double JitterShare = 0.8;

    private readonly double _binWidth;
    private readonly Dictionary<int, double> _steadyLeft = [];

    /// <summary>
    /// The book's body size: the median letter size of the most common size bin (bins of <see cref="SizeBinRatio"/> ×
    /// the median letter size, by letter count); 0 when there is none.
    /// </summary>
    public double BodySize { get; }

    /// <summary>
    /// How much the extracted size of one printed size wobbles in this book: half the spread of the central
    /// <see cref="JitterShare"/> of the letter sizes near the body size (within the heading ratio either way). 0 for a
    /// PDF whose body letters all have one size.
    /// </summary>
    public double SizeJitter { get; }

    /// <summary>
    /// How far apart two letter sizes may be and still be one printed size, in points of this book: the size jitter, but
    /// at least <see cref="MinClusterWidthRatio"/> × body size.
    /// </summary>
    public double SizeTolerance => ToleranceFor(BodySize, SizeJitter);

    /// <summary><see cref="SizeTolerance"/> for a body size and jitter that are not (yet) a metrics object.</summary>
    public static double ToleranceFor(double bodySize, double sizeJitter) =>
        Math.Max(sizeJitter, MinClusterWidthRatio * bodySize);

    /// <summary>Median distance between the baselines of consecutive body-size lines; 0 when there is none.</summary>
    public double LinePitch { get; }

    public PdfBookMetrics(PdfBookLayout layout)
    {
        var sizes = layout.Pages.SelectMany(p => p.Lines).SelectMany(l => l.Words).SelectMany(w => w.Letters)
            .Where(l => l.Size > 0 && !char.IsWhiteSpace(l.Value)).Select(l => l.Size).OrderBy(s => s).ToList();
        _binWidth = sizes.Count == 0 ? 0 : Median(sizes) * SizeBinRatio;
        BodySize = MostCommonSize(sizes);
        SizeJitter = Jitter(sizes, BodySize);
        LinePitch = MedianPitch(layout);
        double tolerance = EdgeToleranceRatio * BodySize;
        foreach (var page in layout.Pages)
            if (SteadyLeftOf(page, tolerance) is { } left) _steadyLeft[page.Number] = left;
    }

    /// <summary>The steady left edge of the body lines of a page, or null for a ragged page.</summary>
    public double? SteadyLeft(int pageNumber) => _steadyLeft.TryGetValue(pageNumber, out var left) ? left : null;

    private double Bin(double size) => Math.Round(size / _binWidth);

    private static double Median(List<double> sorted) => sorted[sorted.Count / 2];

    private double MostCommonSize(List<double> sorted)
    {
        if (sorted.Count == 0) return 0;
        var best = sorted.GroupBy(Bin).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).First();
        return Median(best.ToList());
    }

    private static double Jitter(List<double> sorted, double bodySize)
    {
        var near = sorted.Where(s => s >= bodySize / HeadingSizeRatio
                                     && s <= bodySize * HeadingSizeRatio).ToList();
        if (near.Count == 0) return 0;
        double tail = (1 - JitterShare) / 2;
        double low = near[(int)(tail * near.Count)];
        double high = near[Math.Min(near.Count - 1, (int)((1 - tail) * near.Count))];
        return (high - low) / 2;
    }

    private IEnumerable<PdfLine> BodyLines(PdfPageLayout page) =>
        page.Lines.Where(l => l.HasGeometry && BodySize > 0 && Bin(l.Size) == Bin(BodySize));

    private double MedianPitch(PdfBookLayout layout)
    {
        var pitches = new List<double>();
        foreach (var page in layout.Pages)
        {
            var baselines = BodyLines(page).Select(l => l.Baseline).OrderByDescending(b => b).ToList();
            for (int i = 1; i < baselines.Count; i++) pitches.Add(baselines[i - 1] - baselines[i]);
        }
        if (pitches.Count == 0) return 0;
        pitches.Sort();
        return Median(pitches);
    }

    private double? SteadyLeftOf(PdfPageLayout page, double tolerance)
    {
        var lefts = BodyLines(page).Select(l => l.Left).ToList();
        if (lefts.Count == 0) return null;
        // the most common left edge: the one with the most lines within the tolerance
        double best = lefts.OrderByDescending(x => lefts.Count(y => Math.Abs(y - x) <= tolerance))
            .ThenBy(x => x).First();
        int near = lefts.Count(x => Math.Abs(x - best) <= tolerance);
        return near >= SteadyShare * lefts.Count ? best : null;
    }
}
