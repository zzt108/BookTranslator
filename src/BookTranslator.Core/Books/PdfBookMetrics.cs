namespace BookTranslator.Core.Books;

/// <summary>
/// Book-wide measures of a PDF layout: the body size, the line pitch and, per page, the steady left edge of the body
/// lines. Pages and lines without geometry (page fallback) are ignored.
/// </summary>
public sealed class PdfBookMetrics
{
    private const double SizeBin = 0.5;
    private const double SteadyShare = 0.8;
    private const double SteadyTolerance = 2.0;

    private readonly Dictionary<int, double> _steadyLeft = [];

    /// <summary>The most common letter size of the book by letter count, in 0.5 pt bins; 0 when there is none.</summary>
    public double BodySize { get; }

    /// <summary>Median distance between the baselines of consecutive body-size lines; 0 when there is none.</summary>
    public double LinePitch { get; }

    public PdfBookMetrics(PdfBookLayout layout)
    {
        BodySize = MostCommonSize(layout);
        LinePitch = MedianPitch(layout, BodySize);
        foreach (var page in layout.Pages)
            if (SteadyLeftOf(page, BodySize) is { } left) _steadyLeft[page.Number] = left;
    }

    /// <summary>The steady left edge of the body lines of a page, or null for a ragged page.</summary>
    public double? SteadyLeft(int pageNumber) => _steadyLeft.TryGetValue(pageNumber, out var left) ? left : null;

    /// <summary>A size of 0 (a line without geometry, page fallback) counts as body size.</summary>
    public bool IsBodySize(double size) => size <= 0 || (BodySize > 0 && Bin(size) == Bin(BodySize));

    private static double Bin(double size) => Math.Round(size / SizeBin) * SizeBin;

    private static double MostCommonSize(PdfBookLayout layout)
    {
        var counts = new Dictionary<double, int>();
        foreach (var letter in layout.Pages.SelectMany(p => p.Lines).SelectMany(l => l.Words).SelectMany(w => w.Letters))
        {
            if (letter.Size <= 0 || char.IsWhiteSpace(letter.Value)) continue;
            double bin = Bin(letter.Size);
            counts[bin] = counts.GetValueOrDefault(bin) + 1;
        }
        return counts.Count == 0 ? 0 : counts.OrderByDescending(c => c.Value).ThenBy(c => c.Key).First().Key;
    }

    private static IEnumerable<PdfLine> BodyLines(PdfPageLayout page, double bodySize) =>
        page.Lines.Where(l => l.HasGeometry && bodySize > 0 && Bin(l.Size) == Bin(bodySize));

    private static double MedianPitch(PdfBookLayout layout, double bodySize)
    {
        var pitches = new List<double>();
        foreach (var page in layout.Pages)
        {
            var baselines = BodyLines(page, bodySize).Select(l => l.Baseline).OrderByDescending(b => b).ToList();
            for (int i = 1; i < baselines.Count; i++) pitches.Add(baselines[i - 1] - baselines[i]);
        }
        if (pitches.Count == 0) return 0;
        pitches.Sort();
        return pitches[pitches.Count / 2];
    }

    private static double? SteadyLeftOf(PdfPageLayout page, double bodySize)
    {
        var lefts = BodyLines(page, bodySize).Select(l => l.Left).ToList();
        if (lefts.Count == 0) return null;
        // the most common left edge: the one with the most lines within the tolerance
        double best = lefts.OrderByDescending(x => lefts.Count(y => Math.Abs(y - x) <= SteadyTolerance))
            .ThenBy(x => x).First();
        int near = lefts.Count(x => Math.Abs(x - best) <= SteadyTolerance);
        return near >= SteadyShare * lefts.Count ? best : null;
    }
}
