using System.IO.Compression;
using Reqnroll;
using SpecCatalog;

namespace BookTranslator.Specs.Steps;

/// <summary>Writes an EPUB source page by page, with an optional <c>nav</c> page or NCX file.</summary>
[Binding]
public sealed class EpubSteps(RunContext context)
{
    private readonly List<(string File, string Body)> _pages = [];
    private string? _nav;
    private string? _ncx;

    [Given("an EPUB source with the pages:")]
    public void GivenPages(DataTable table)
    {
        _pages.AddRange(table.Rows.Select(r => (Cell(r, "file"), Cell(r, "body"))));
        Write();
    }

    [Given("the EPUB nav list {}")]
    public void GivenNav(TextArg items)
    {
        _nav = items.Value;
        Write();
    }

    [Given("the EPUB NCX map {}")]
    public void GivenNcx(TextArg points)
    {
        _ncx = points.Value;
        Write();
    }

    private void Write()
    {
        var file = context.Project.SourceFile;
        if (file != RunContext.DefaultSourceFile)
            throw new InvalidOperationException($"This source cannot be written to \"{file}\".");
        Directory.CreateDirectory(context.Paths.SourceFolder);
        var path = context.Paths.Source(file);
        File.Delete(path);
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        Add(zip, "META-INF/container.xml",
            "<container><rootfiles><rootfile full-path=\"OEBPS/content.opf\"/></rootfiles></container>");

        var manifest = string.Concat(_pages.Select((p, i) => $"<item id=\"p{i}\" href=\"{p.File}\"/>"));
        if (_nav is not null) manifest += "<item id=\"nav\" href=\"nav.xhtml\" properties=\"nav\"/>";
        if (_ncx is not null) manifest += "<item id=\"ncx\" href=\"toc.ncx\"/>";
        var spine = string.Concat(_pages.Select((_, i) => $"<itemref idref=\"p{i}\"/>"));
        Add(zip, "OEBPS/content.opf",
            $"<package><metadata><title>T</title></metadata><manifest>{manifest}</manifest>"
            + $"<spine toc=\"ncx\">{spine}</spine></package>");

        foreach (var page in _pages) Add(zip, "OEBPS/" + page.File, Xhtml(page.Body));
        if (_nav is not null) Add(zip, "OEBPS/nav.xhtml", Xhtml($"<nav epub:type=\"toc\"><ol>{_nav}</ol></nav>"));
        if (_ncx is not null)
            Add(zip, "OEBPS/toc.ncx",
                $"<ncx xmlns=\"http://www.daisy.org/z3986/2005/ncx/\"><navMap>{_ncx}</navMap></ncx>");
    }

    private static string Xhtml(string body) =>
        "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<!DOCTYPE html>\n"
        + "<html xmlns=\"http://www.w3.org/1999/xhtml\" xmlns:epub=\"http://www.idpf.org/2007/ops\">"
        + $"<head><title>t</title></head><body>{body}</body></html>";

    private static string Cell(DataTableRow row, string column) => new ArgumentTransformations().ToText(row[column]).Value!;

    private static void Add(ZipArchive zip, string name, string content)
    {
        using var writer = new StreamWriter(zip.CreateEntry(name).Open());
        writer.Write(content);
    }
}
