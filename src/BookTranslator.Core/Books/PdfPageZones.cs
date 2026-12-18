using System.Text.RegularExpressions;

namespace BookTranslator.Core.Books;

/// <summary>
/// The zones above and below the body of a page (spec 3.4 steps 1–2): a zone line of digits only is a page number, a
/// zone line repeated in the same zone of a page nearby is a running header or footer; both are dropped; a bare number the zones miss is found by its numbering sequence (<see cref="PdfPageNumbers"/>). A zone is
/// the lines above the first or below the last clear gap of the page's line stack; without such a gap, the page's
/// first or last line. A page without geometry keeps today's text-level rule: digits-only lines go wherever they
/// stand, the zones are its first and last line.
/// </summary>
internal static class PdfPageZones
{
    /// <summary>A zone holds at most this many lines; more lines above the first gap are no zone.</summary>
    public const int MaxZoneLines = 2;

    /// <summary>Two pages away covers headers that alternate between odd and even pages.</summary>
    public const int HeaderReach = 2;

    private static readonly Regex PageNumber = new(@"^\d{1,4}$", RegexOptions.CultureInvariant);

    public static bool IsPageNumber(string text) => PageNumber.IsMatch(PdfStrings.Visible(text).Trim());

    /// <summary>Drops the page numbers and running headers and footers of every page, in place.</summary>
    public static void Clean(List<List<PdfLine>> pages, PdfBookMetrics metrics)
    {
        var zones = new List<(List<int> Top, List<int> Bottom)>();
        var drop = new List<HashSet<int>>();
        foreach (var lines in pages)
        {
            var dropped = new HashSet<int>();
            if (lines.Any(l => l.HasGeometry))
            {
                var zone = Zones(lines, metrics.LinePitch);
                dropped.UnionWith(zone.Top.Concat(zone.Bottom).Where(i => IsPageNumber(lines[i].Text)));
                zones.Add((zone.Top.Where(i => !dropped.Contains(i)).ToList(),
                           zone.Bottom.Where(i => !dropped.Contains(i)).ToList()));
            }
            else
            {
                // text-level, as before: a bare number goes anywhere, then the first and last line are the zones
                dropped.UnionWith(Enumerable.Range(0, lines.Count).Where(i => IsPageNumber(lines[i].Text)));
                var kept = Enumerable.Range(0, lines.Count)
                    .Where(i => !dropped.Contains(i) && lines[i].Text.Length > 0).ToList();
                zones.Add(kept.Count == 0 ? ([], []) : ([kept[0]], [kept[^1]]));
            }
            drop.Add(dropped);
        }

        // a bare number the zone rule missed, found by its numbering sequence; a page that lost a page number to the
        // zone rule loses no second one, and the dropped line is no zone line either
        foreach (var (p, i) in PdfPageNumbers.Find(pages, metrics))
        {
            if (drop[p].Count > 0) continue;
            drop[p].Add(i);
            zones[p].Top.Remove(i);
            zones[p].Bottom.Remove(i);
        }

        // the keys are taken before any line goes; a header repeats in about the same size (within the book's size
        // wobble), so a chapter title above a smaller running header of the same words stays
        double width = metrics.SizeTolerance;
        var tops = zones.Select((z, p) => z.Top.Select(i => Key(pages[p][i])).ToList()).ToList();
        var bottoms = zones.Select((z, p) => z.Bottom.Select(i => Key(pages[p][i])).ToList()).ToList();
        for (int p = 0; p < pages.Count; p++)
        {
            drop[p].UnionWith(zones[p].Top.Where(i => IsRepeated(tops, p, Key(pages[p][i]), width)));
            drop[p].UnionWith(zones[p].Bottom.Where(i => IsRepeated(bottoms, p, Key(pages[p][i]), width)));
        }
        for (int p = 0; p < pages.Count; p++)
            foreach (int i in drop[p].OrderDescending()) pages[p].RemoveAt(i);
    }

    /// <summary>
    /// The top and bottom zone of a page with geometry, as indices into <paramref name="lines"/>. The lines are
    /// stacked by position (top first); a gap is measured between consecutive baselines.
    /// </summary>
    private static (List<int> Top, List<int> Bottom) Zones(List<PdfLine> lines, double linePitch)
    {
        var page = new PdfPageStack(lines, linePitch);
        var stack = page.Order;
        var gaps = page.Gaps;
        if (stack.Count == 0) return ([], []);

        var top = gaps.Count > 0 && gaps[0] <= MaxZoneLines
            ? stack.Take(gaps[0]).ToList()
            : FirstLine(stack, lines);
        var bottom = gaps.Count > 0 && stack.Count - gaps[^1] <= MaxZoneLines
            ? stack.Skip(gaps[^1]).ToList()
            : FirstLine(Enumerable.Reverse(stack).ToList(), lines);
        return (top, bottom);
    }

    /// <summary>
    /// The fallback zone: the first line of the stack; a page number there does not count, the line after it is the
    /// zone too (a header below a page number, as the text-level rule saw it).
    /// </summary>
    private static List<int> FirstLine(List<int> stack, List<PdfLine> lines)
    {
        var zone = new List<int>();
        foreach (int i in stack)
        {
            zone.Add(i);
            if (!IsPageNumber(lines[i].Text)) break;
        }
        return zone;
    }

    private static string HeaderKey(string line) =>
        Regex.Replace(Regex.Replace(PdfStrings.Visible(line), @"\d+", "#"), @"\s+", " ").Trim();

    private static (string Text, double Size) Key(PdfLine line) => (HeaderKey(line.Text), line.Size);

    private static bool IsRepeated(List<List<(string Text, double Size)>> keys, int page, (string Text, double Size) key,
                                   double sizeWidth) =>
        Enumerable.Range(page - HeaderReach, 2 * HeaderReach + 1)
            .Any(other => other != page && other >= 0 && other < keys.Count
                          && keys[other].Any(k => k.Text == key.Text && Math.Abs(k.Size - key.Size) <= sizeWidth + 1e-6));
}
