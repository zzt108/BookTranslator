using System.Globalization;
using System.IO.Compression;
using BookTranslator.Core.Books;
using Reqnroll;
using SpecCatalog;

namespace BookTranslator.Specs.Steps;

[Binding]
public sealed class ReadingSteps(TempFolder temp, RunContext context)
{
    private readonly List<(string Id, string Href, string File, string Text)> _items = [];
    private readonly List<string> _spine = [];
    private readonly List<(int Page, string Line)> _pageLines = [];
    private IReadOnlyList<string> _paragraphs = [];
    private Book? _book;

    /// <summary>Both readings of a page: the block reader EPUBs go through, and the fallback it must agree with.</summary>
    [When("the XHTML {} is split into paragraphs")]
    public void WhenXhtmlIsSplit(TextArg html)
    {
        _paragraphs = XhtmlBlocks.Paragraphs($"<html><body>{html.Value}</body></html>")
                      ?? throw new InvalidOperationException("The XHTML of the example is not XML.");
        BookReader.HtmlToParagraphs(html.Value!).Should().Equal(_paragraphs);
    }

    [When("the non-XML page {} is split into paragraphs")]
    public void WhenBrokenXhtmlIsSplit(TextArg html)
    {
        XhtmlBlocks.Paragraphs(html.Value!).Should().BeNull();
        _paragraphs = BookReader.HtmlToParagraphs(html.Value!);
    }

    /// <summary>The optional page column puts the lines on several pages; a number left out is an empty page.</summary>
    [Given("a PDF page with the lines:")]
    public void GivenPageLines(DataTable table)
    {
        bool paged = table.Header.Contains("page");
        _pageLines.AddRange(table.Rows.Select(r =>
            (paged ? int.Parse(r["page"], CultureInfo.InvariantCulture) : 1, Cell(r, "line"))));
    }

    [When("the page is split into paragraphs")]
    public void WhenPageIsSplit()
    {
        var pages = Enumerable.Range(1, _pageLines.Max(l => l.Page))
            .Select(page => string.Join('\n', _pageLines.Where(l => l.Page == page).Select(l => l.Line)))
            .ToList();
        _paragraphs = PdfBookReader.PdfPagesToParagraphs(pages, TextRules.For(context.Project.From))
            .Select(p => p.Text).ToList();
    }

    [Then("the paragraphs are {}")]
    public void ThenParagraphsAre(ListArg expected) => _paragraphs.Should().Equal(expected.Items);

    [Given("an EPUB with the manifest items:")]
    public void GivenManifestItems(DataTable table) =>
        _items.AddRange(table.Rows.Select(r => (Cell(r, "id"), Cell(r, "href"), Cell(r, "file"), Cell(r, "text"))));

    [Given("the EPUB spine is {}")]
    public void GivenSpine(ListArg ids) => _spine.AddRange(ids.Items);

    [When("the EPUB is read")]
    public void WhenEpubIsRead()
    {
        var path = temp.File("book.epub");
        using (var zip = ZipFile.Open(path, ZipArchiveMode.Create))
        {
            Add(zip, "META-INF/container.xml",
                "<container><rootfiles><rootfile full-path=\"OEBPS/content.opf\"/></rootfiles></container>");
            var manifest = string.Concat(_items.Select(i => $"<item id=\"{i.Id}\" href=\"{i.Href}\"/>"));
            var spine = string.Concat(_spine.Select(id => $"<itemref idref=\"{id}\"/>"));
            Add(zip, "OEBPS/content.opf",
                $"<package><metadata><title>T</title></metadata><manifest>{manifest}</manifest><spine>{spine}</spine></package>");
            foreach (var item in _items) Add(zip, "OEBPS/" + item.File, $"<html><body><p>{item.Text}</p></body></html>");
        }
        _book = BookReader.Read(path, pdfPagesPerChapter: 15, TextRules.Spaced);
    }

    [When("the source book is read")]
    public void WhenSourceBookIsRead()
    {
        _book = BookReader.Read(context.Paths.Source(context.Project.SourceFile), pdfPagesPerChapter: 15,
            TextRules.For(context.Project.From));
        _paragraphs = _book.Chapters.SelectMany(c => c.Paragraphs).ToList();
    }

    /// <summary>
    /// Reads the source PDF to its body blocks and notes and collects them as one chapter, notes at its end: the
    /// PDF reader's own chapter building does not take the notes yet.
    /// </summary>
    [When("the source PDF is read with its notes")]
    public void WhenSourcePdfIsReadWithNotes()
    {
        using var doc = UglyToad.PdfPig.PdfDocument.Open(context.Paths.Source(context.Project.SourceFile));
        var text = PdfBookReader.Paragraphs(PdfLayoutReader.Read(doc), TextRules.For(context.Project.From));
        var notes = text.Notes.ToDictionary(n => n.Key, n => n.Text);
        _paragraphs = NoteCollector.Collect([text.Blocks], notes).Chapters.SelectMany(c => c.Paragraphs).ToList();
    }

    [Then("the book authors are {}")]
    public void ThenBookAuthorsAre(ListArg expected) => _book!.Authors.Should().Equal(expected.Items);

    [When("the source book is read with {int} page(s) per chapter")]
    public void WhenSourceBookIsReadInPages(int pages) =>
        _book = BookReader.Read(context.Paths.Source(context.Project.SourceFile), pages,
            TextRules.For(context.Project.From));

    [Then("the book title is {}")]
    public void ThenBookTitleIs(TextArg expected) => _book!.Title.Should().Be(expected.Value);

    [Then("the chapters are {}")]
    public void ThenChaptersAre(ListArg expected) =>
        _book!.Chapters.Select(c => string.Join("\n", c.Paragraphs)).Should().Equal(expected.Items);

    [Then("the table of contents is:")]
    public void ThenTableOfContentsIs(DataTable table) =>
        _book!.Toc.Should().NotBeNull().And.Subject
            .Select(e => $"{e.Label} | {e.Level} | {e.Chapter + 1} | {e.Paragraph + 1}")
            .Should().Equal(table.Rows.Select(r =>
                $"{Cell(r, "label")} | {r["level"]} | {r["chapter"]} | {r["paragraph"]}"));

    [Then("the table of contents is empty")]
    public void ThenTableOfContentsIsEmpty() => (_book!.Toc ?? []).Should().BeEmpty();

    private static string Cell(DataTableRow row, string column) => new ArgumentTransformations().ToText(row[column]).Value!;

    private static void Add(ZipArchive zip, string name, string content)
    {
        using var writer = new StreamWriter(zip.CreateEntry(name).Open());
        writer.Write(content);
    }
}
