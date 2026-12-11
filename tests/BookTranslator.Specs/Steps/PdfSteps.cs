using System.Globalization;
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
    private readonly List<(string Title, int Page, int Level)> _bookmarks = [];

    [Given("a source PDF with the pages:")]
    public void GivenPages(DataTable table)
    {
        _pages.AddRange(table.Rows.Select(r => Cell(r, "text")));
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
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        foreach (var text in _pages)
        {
            var page = builder.AddPage(PageSize.A4);
            if (text.Length > 0) page.AddText(text, 12, new PdfPoint(25, 700), font);
        }
        if (_bookmarks.Count > 0)
        {
            int next = 0;
            builder.Bookmarks = new Bookmarks(Nodes(ref next, level: 1));
        }
        Directory.CreateDirectory(context.Paths.SourceFolder);
        File.WriteAllBytes(context.Paths.Source(context.Project.SourceFile), builder.Build());
    }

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
