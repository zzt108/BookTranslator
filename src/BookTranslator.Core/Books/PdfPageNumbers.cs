using System.Text.RegularExpressions;

namespace BookTranslator.Core.Books;

/// <summary>
/// The page numbers the zone rule (<see cref="PdfPageZones"/>) cannot see by position: a bare number in one of the
/// first or last two lines of a page is a page number when another page nearby continues the same numbering, that is
/// when the number minus the page's printed-page index (its list index + 1) is the same there. The sequence is the one
/// property every page number has, whatever the layout. A page without geometry is not looked at.
/// </summary>
internal static class PdfPageNumbers
{
    /// <summary>How many lines at each edge of the page's position stack can hold a page number.</summary>
    public const int EdgeLines = 2;

    private static readonly Regex Number = new(@"^[0-9]{1,4}$", RegexOptions.CultureInvariant);
    private static readonly Regex AtStart = new(@"^([0-9]{1,4})\s", RegexOptions.CultureInvariant);
    private static readonly Regex AtEnd = new(@"\s([0-9]{1,4})$", RegexOptions.CultureInvariant);

    /// <summary>
    /// Per page index, the index into that page's lines of the bare number that continues the numbering of the pages
    /// around it. At most one line per page; the one nearer the top goes when two qualify. Pages without a number, or
    /// without geometry, are missing from the result.
    /// </summary>
    public static Dictionary<int, int> Find(List<List<PdfLine>> pages, PdfBookMetrics metrics)
    {
        var edges = pages.Select(lines => lines.Any(l => l.HasGeometry)
            ? EdgeIndices(new PdfPageStack(lines, metrics.LinePitch).Order)
            : []).ToList();
        var offsets = edges.Select((edge, p) => edge
            .SelectMany(i => AnchorNumbers(pages[p][i].Text))
            .Select(n => n - (p + 1)).ToHashSet()).ToList();

        var found = new Dictionary<int, int>();
        for (int p = 0; p < pages.Count; p++)
            foreach (int i in edges[p])
            {
                if (!Number.IsMatch(Trimmed(pages[p][i].Text))) continue;
                int offset = int.Parse(Trimmed(pages[p][i].Text)) - (p + 1);
                if (!Confirmed(offsets, p, offset)) continue;
                found[p] = i;
                break;
            }
        return found;
    }

    /// <summary>The first and last <see cref="EdgeLines"/> lines of the stack, top first, each line once.</summary>
    private static List<int> EdgeIndices(List<int> stack) =>
        stack.Take(EdgeLines).Concat(stack.Skip(EdgeLines).TakeLast(EdgeLines)).ToList();

    /// <summary>The numbers of a line that can be a page number: the whole line, or its first or last word.</summary>
    private static IEnumerable<int> AnchorNumbers(string text)
    {
        string line = Trimmed(text);
        if (Number.IsMatch(line)) return [int.Parse(line)];
        var numbers = new List<int>();
        var start = AtStart.Match(line);
        if (start.Success) numbers.Add(int.Parse(start.Groups[1].Value));
        var end = AtEnd.Match(line);
        if (end.Success) numbers.Add(int.Parse(end.Groups[1].Value));
        return numbers;
    }

    private static string Trimmed(string text) => PdfStrings.Visible(text).Trim();

    /// <summary>True when another page within the header reach has an anchor with this offset.</summary>
    private static bool Confirmed(List<HashSet<int>> offsets, int page, int offset) =>
        Enumerable.Range(page - PdfPageZones.HeaderReach, 2 * PdfPageZones.HeaderReach + 1)
            .Any(other => other != page && other >= 0 && other < offsets.Count && offsets[other].Contains(offset));
}
