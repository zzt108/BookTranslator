using System.Globalization;
using NUnit.Framework;
using Reqnroll;
using SpecCatalog;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Outline;
using UglyToad.PdfPig.Outline.Destinations;
using UglyToad.PdfPig.Writer;

namespace BookTranslator.Specs.Steps;

/// <summary>Writes a PDF source with one line of text per page and, optionally, bookmarks.</summary>
[Binding]
public sealed class PdfSteps(RunContext context)
{
    private readonly List<string> _pages = [];
    private readonly List<PlacedLine> _lines = [];
    private readonly List<(string Title, int Page, int Level)> _bookmarks = [];

    [Given("a source PDF with the pages:")]
    public void GivenPages(DataTable table)
    {
        _pages.AddRange(table.Rows.Select(r => Cell(r, "text")));
        Write();
    }

    /// <summary>
    /// Lines placed by geometry. Columns: page, line, optional size (default 12), gap (extra points above the line)
    /// x (default 25) and bold (<c>true</c> = bold type, otherwise regular). <c>{1}</c> (any digits) in a line is a mark: digits of 6 pt raised by 6 pt.
    /// </summary>
    [Given("a source PDF with the lines:")]
    public void GivenLines(DataTable table)
    {
        bool Has(string column) => table.Header.Contains(column);
        foreach (var row in table.Rows)
            _lines.Add(new PlacedLine(Number(row["page"]), Cell(row, "line"),
                Has("size") ? Double(row["size"]) : 12, Has("gap") ? Double(row["gap"]) : 0,
                Has("x") ? Double(row["x"]) : 25, Has("bold") && row["bold"] == "true"));
        Write();
    }

    [Given("the PDF bookmarks:")]
    public void GivenBookmarks(DataTable table)
    {
        _bookmarks.AddRange(table.Rows.Select(r => (Cell(r, "title"), Number(r["page"]), Number(r["level"]))));
        Write();
    }

    private void Write()
    {
        if (context.Project.SourceFile == RunContext.DefaultSourceFile)
            context.Project = context.Project with { SourceFile = "book.pdf" };
        var builder = new PdfDocumentBuilder();
        var font = NeedsCjk() ? CjkFont(builder) : builder.AddStandard14Font(Standard14Font.Helvetica);
        var boldFont = NeedsCjk() ? font : builder.AddStandard14Font(Standard14Font.HelveticaBold);
        foreach (var text in _pages)
        {
            var page = builder.AddPage(PageSize.A4);
            if (text.Length > 0) page.AddText(text, 12, new PdfPoint(25, 700), font);
        }
        for (int number = 1; number <= _lines.Select(l => l.Page).DefaultIfEmpty().Max(); number++)
        {
            var page = builder.AddPage(PageSize.A4);
            double y = 760;
            foreach (var line in _lines.Where(l => l.Page == number))
            {
                y -= line.Size * 1.2 + line.Gap;
                Place(page, line.Bold ? boldFont : font, line, y);
            }
        }
        if (_bookmarks.Count > 0)
        {
            int next = 0;
            builder.Bookmarks = new Bookmarks(Nodes(ref next, level: 1));
        }
        Directory.CreateDirectory(context.Paths.SourceFolder);
        File.WriteAllBytes(context.Paths.Source(context.Project.SourceFile), builder.Build());
    }

    private bool NeedsCjk() => _pages.Concat(_lines.Select(l => l.Text)).Any(t => t.Any(c => c >= '\u2E80'));

    /// <summary>
    /// A font with Chinese letters: the PDF writer has none of its own, so the first CJK font of Windows is embedded.
    /// The scenario is skipped (not failed) on a machine without one.
    /// </summary>
    private static PdfDocumentBuilder.AddedFont CjkFont(PdfDocumentBuilder builder)
    {
        string folder = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        var file = new[] { "msyh.ttc", "simsun.ttc", "mingliub.ttc" }.Select(n => Path.Combine(folder, n))
            .FirstOrDefault(File.Exists);
        if (file is null) Assert.Ignore("No CJK font on this machine; the Chinese PDF cannot be generated.");
        return builder.AddTrueTypeFont(FirstFontOf(File.ReadAllBytes(file!)));
    }

    /// <summary>A TrueType collection (.ttc) as the single font file the PDF writer takes: its first font.</summary>
    private static byte[] FirstFontOf(byte[] file)
    {
        if (file.Length < 12 || System.Text.Encoding.ASCII.GetString(file, 0, 4) != "ttcf") return file;
        int U16(int at) => file[at] << 8 | file[at + 1];
        int U32(int at) => U16(at) << 16 | U16(at + 2);
        int start = U32(12);
        int tables = U16(start + 4);
        using var output = new MemoryStream();
        int directory = 12 + 16 * tables;
        output.Write(file, start, 12);
        var bodies = new List<(int From, int Length)>();
        int next = directory;
        for (int i = 0; i < tables; i++)
        {
            int record = start + 12 + 16 * i;
            int length = U32(record + 12);
            output.Write(file, record, 8);
            output.Write([(byte)(next >> 24), (byte)(next >> 16), (byte)(next >> 8), (byte)next]);
            output.Write(file, record + 12, 4);
            bodies.Add((U32(record + 8), length));
            next += (length + 3) & ~3;
        }
        foreach (var (from, length) in bodies)
        {
            output.Write(file, from, length);
            for (int pad = length; (pad & 3) != 0; pad++) output.WriteByte(0);
        }
        return output.ToArray();
    }

    private const double MarkSize = 6, MarkRise = 6;

    private static void Place(PdfPageBuilder page, PdfDocumentBuilder.AddedFont font, PlacedLine line, double y)
    {
        double x = line.X;
        // the split keeps the captured mark digits at the odd indices
        var parts = System.Text.RegularExpressions.Regex.Split(line.Text, @"\{(\d+)\}");
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i].Length == 0) continue;
            x = i % 2 == 1
                ? Put(page, font, parts[i], MarkSize, x, y + MarkRise)
                : Put(page, font, parts[i], line.Size, x, y);
        }
    }

    private static double Put(PdfPageBuilder page, PdfDocumentBuilder.AddedFont font, string text, double size,
                              double x, double y) =>
        page.AddText(text, size, new PdfPoint(x, y), font)[^1].EndBaseLine.X;

    private sealed record PlacedLine(int Page, string Text, double Size, double Gap, double X, bool Bold);

    private static double Double(string cell) => double.Parse(cell, CultureInfo.InvariantCulture);

    private List<BookmarkNode> Nodes(ref int next, int level)
    {
        var nodes = new List<BookmarkNode>();
        while (next < _bookmarks.Count && _bookmarks[next].Level == level)
        {
            var (title, page, _) = _bookmarks[next++];
            var children = Nodes(ref next, level + 1);
            nodes.Add(new DocumentBookmarkNode(title, level - 1,
                new ExplicitDestination(page, ExplicitDestinationType.FitPage, ExplicitDestinationCoordinates.Empty),
                children));
        }
        return nodes;
    }

    private static int Number(string cell) => int.Parse(cell, CultureInfo.InvariantCulture);

    private static string Cell(DataTableRow row, string column) => new ArgumentTransformations().ToText(row[column]).Value!;
}
